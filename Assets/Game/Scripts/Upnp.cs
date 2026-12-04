// Upnp.cs
// Asks the home router to forward the co-op port to this PC (UPnP "Internet
// Gateway Device" port mapping), so a friend on the internet can join without
// changing router settings by hand. Works only if the router has UPnP turned
// on; the result is shown on the co-op screen either way.
//
// Steps: find the router (SSDP broadcast), read its description, then call
// AddPortMapping on its WAN connection service. GetExternalIPAddress tells
// the host which address to give their friend.

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

public static class Upnp
{
    public static string Result = "";           // A plain sentence for the player.
    public static string PublicAddress = "";
    static string controlUrl, serviceType;
    static int mappedPort;

    public static void OpenAsync(int port)
    {
        Result = "Asking the router to open port " + port + "...";
        new Thread(() =>
        {
            try
            {
                if (!FindRouter()) { Result = "The router did not answer (UPnP may be off). To play over the internet, forward TCP port " + port + " to " + Coop.LocalAddress() + "."; return; }
                string local = Coop.LocalAddress();
                Soap("AddPortMapping",
                    "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>TCP</NewProtocol>" +
                    "<NewInternalPort>" + port + "</NewInternalPort><NewInternalClient>" + local + "</NewInternalClient><NewEnabled>1</NewEnabled>" +
                    "<NewPortMappingDescription>Pyramid 3D co-op</NewPortMappingDescription><NewLeaseDuration>0</NewLeaseDuration>");
                mappedPort = port;
                // Version 2.14: the same port by UDP carries co-op voice chat (if the router refuses, voice uses the TCP link).
                try
                {
                    Soap("AddPortMapping",
                        "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>UDP</NewProtocol>" +
                        "<NewInternalPort>" + port + "</NewInternalPort><NewInternalClient>" + local + "</NewInternalClient><NewEnabled>1</NewEnabled>" +
                        "<NewPortMappingDescription>Pyramid 3D voice chat</NewPortMappingDescription><NewLeaseDuration>0</NewLeaseDuration>");
                }
                catch (Exception) { }
                string reply = Soap("GetExternalIPAddress", "");
                Match address = Regex.Match(reply, "<NewExternalIPAddress>([^<]*)</NewExternalIPAddress>");
                PublicAddress = address.Success ? address.Groups[1].Value : "";
                Result = "The router opened port " + port + " automatically." + (PublicAddress.Length > 0 ? " Friends on the internet join " + PublicAddress + ":" + port + "." : "");
            }
            catch (Exception problem)
            {
                Result = "The router refused to open port " + port + " (" + problem.Message + "). Forward TCP port " + port + " to " + Coop.LocalAddress() + " in the router's settings.";
            }
        }) { IsBackground = true }.Start();
    }

    public static void CloseAsync()
    {
        if (mappedPort == 0 || controlUrl == null) return;
        int port = mappedPort;
        mappedPort = 0;
        new Thread(() =>
        {
            try { Soap("DeletePortMapping", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>TCP</NewProtocol>"); }
            catch (Exception) { }
            try { Soap("DeletePortMapping", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>UDP</NewProtocol>"); }
            catch (Exception) { }
        }) { IsBackground = true }.Start();
    }

    static bool FindRouter()
    {
        string search = "M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\n\r\n";
        using (UdpClient udp = new UdpClient())
        {
            udp.Client.ReceiveTimeout = 3000;
            byte[] data = Encoding.ASCII.GetBytes(search);
            udp.Send(data, data.Length, new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900));
            IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
            string reply;
            try { reply = Encoding.ASCII.GetString(udp.Receive(ref from)); }
            catch (SocketException) { return false; }
            Match location = Regex.Match(reply, "LOCATION:\\s*(\\S+)", RegexOptions.IgnoreCase);
            if (!location.Success) return false;
            Uri description = new Uri(location.Groups[1].Value);
            string xml;
            using (WebClient web = new WebClient()) xml = web.DownloadString(description);
            foreach (string type in new[] { "urn:schemas-upnp-org:service:WANIPConnection:1", "urn:schemas-upnp-org:service:WANIPConnection:2", "urn:schemas-upnp-org:service:WANPPPConnection:1" })
            {
                int at = xml.IndexOf(type, StringComparison.Ordinal);
                if (at < 0) continue;
                Match control = Regex.Match(xml.Substring(at), "<controlURL>([^<]*)</controlURL>");
                if (!control.Success) continue;
                controlUrl = new Uri(description, control.Groups[1].Value).ToString();
                serviceType = type;
                return true;
            }
            return false;
        }
    }

    static string Soap(string action, string arguments)
    {
        string body = "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                      "<s:Body><u:" + action + " xmlns:u=\"" + serviceType + "\">" + arguments + "</u:" + action + "></s:Body></s:Envelope>";
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create(controlUrl);
        request.Method = "POST";
        request.ContentType = "text/xml; charset=\"utf-8\"";
        request.Headers.Add("SOAPACTION", "\"" + serviceType + "#" + action + "\"");
        request.Timeout = 5000;
        byte[] bytes = Encoding.UTF8.GetBytes(body);
        using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
        using (WebResponse response = request.GetResponse())
        using (StreamReader read = new StreamReader(response.GetResponseStream())) return read.ReadToEnd();
    }
}

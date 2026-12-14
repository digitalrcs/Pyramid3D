using System.Collections.Generic;
using UnityEngine;

public partial class Hud
{
    int tradeOpened = -1, givePage, askPage, requestIndex;

    void DrawTrade(GameState state)
    {
        if (tradeOpened != PartnerTrade.OpenedFrame)
        {
            givePage = askPage = requestIndex = 0;
            tradeOpened = PartnerTrade.OpenedFrame;
        }
        string partner = string.IsNullOrEmpty(Coop.PartnerName) ? "your partner" : Coop.PartnerName;
        if (PartnerTrade.PickKey != "") { DrawTradePicker(partner); return; }

        float s = MenuView.Scale;
        Rect p = Inscription(1280, 998);
        Rect R(float x, float y, float w, float h) => new Rect(p.x + x*s, p.y + y*s, w*s, h*s);
        MenuView.Text(R(58,36,870,62), "Trade with " + partner, 40*s, MenuView.Gold, true);
        MenuView.Text(R(945,40,274,56), "Co-op stays live", 21*s, MenuView.Jade, false, TextAnchor.MiddleRight);
        MenuView.Text(R(60,101,1160,51), string.IsNullOrEmpty(PartnerTrade.Status) ?
            "Giving sends an item. Asking lets your partner decide." : PartnerTrade.Status,
            23*s, MenuView.Paper, false, TextAnchor.MiddleLeft, true);
        MenuView.Line(p.x + 60*s, p.y + 169*s, 1160*s, MenuView.Rule);
        int first = 184;
        var requests = PartnerTrade.Asked;
        if (requests.Count > 0)
        {
            requestIndex = Mathf.Clamp(requestIndex, 0, requests.Count - 1);
            var request = requests[requestIndex];
            int offer = Mathf.Min(request.amount, PartnerTrade.Have(state, request.key));
            MenuView.Fill(R(54,185,1172,82), new Color32(8, 14, 16, 180));
            MenuView.Text(R(70,190,515,69), "Requested   " + PartnerTrade.Amount(request.key, request.amount),
                23*s, MenuView.Gold, true, TextAnchor.MiddleLeft, true);
            if (requests.Count > 1)
            {
                if (MenuView.Button(R(591,196,57,57), "‹")) requestIndex = (requestIndex + requests.Count - 1) % requests.Count;
                MenuView.Text(R(650,196,88,57), (requestIndex + 1) + " / " + requests.Count, 19*s, MenuView.Paper, false, TextAnchor.MiddleCenter);
                if (MenuView.Button(R(740,196,57,57), "›")) requestIndex = (requestIndex + 1) % requests.Count;
            }
            if (offer > 0 && MenuView.Button(R(819,196,194,57), "Give" + (PartnerTrade.Counted(request.key) ? " " + offer : ""), true))
                PartnerTrade.Give(game, request.key, offer);
            if (MenuView.Button(R(1024,196,186,57), offer > 0 ? "Keep" : "Decline")) PartnerTrade.Refuse(request);
            first = 282;
        }
        int fits = (786 - first - 56) / 61;
        DrawOffers(PartnerTrade.Offer(state), false, 58, ref givePage);
        DrawOffers(PartnerTrade.PartnerHas, true, 657, ref askPage);
        MenuView.Line(p.x + 60*s, p.y + 869*s, 1160*s, MenuView.Rule);
        string space = PartnerTrade.PackSpace(state) + " free spaces in your satchel   •   " + PartnerTrade.PartnerFree + " in theirs";
        MenuView.Text(R(60,894,822,58), space, 21*s, MenuView.Muted);
        if (MenuView.Button(R(940,889,279,62), "Back to game"))
        {
            PartnerTrade.Close();
            game.MenuClosedFrame = Time.frameCount;
        }

        void DrawOffers(List<string> keys, bool asking, int left, ref int page)
        {
            int pages = Mathf.Max(1, (keys.Count + fits - 1) / fits);
            page = Mathf.Clamp(page, 0, pages - 1);
            MenuView.Text(R(left+4,first,556,54), asking ? "Ask for" : "Give", 29*s, MenuView.Gold, true);
            if (keys.Count == 0) MenuView.Text(R(left+4,first+57,550,57), asking ? "No items offered." : "Your pack is empty.", 23*s, MenuView.Muted);
            for (int row = 0; row < fits; row++)
            {
                int index = page * fits + row;
                if (index >= keys.Count) break;
                string key = keys[index];
                int amount = -1;
                if (PartnerTrade.Counted(key))
                    amount = !asking ? PartnerTrade.Have(state, key) : PartnerTrade.PartnerCount.TryGetValue(key, out int n) ? n : 1;
                string name = PartnerTrade.Label(key, amount);
                if (name.Length > 0) name = char.ToUpperInvariant(name[0]) + name.Substring(1);
                if (MenuView.Button(R(left, first + 56 + row * 61, 563, 55), name))
                    PartnerTrade.Choose(game, key, asking);
            }
            if (pages < 2) return;
            if (MenuView.Button(R(left,797,153,54), "Previous")) page = (page + pages - 1) % pages;
            MenuView.Text(R(left+167,797,228,54), "Page " + (page+1) + " of " + pages, 22*s, MenuView.Paper, false, TextAnchor.MiddleCenter);
            if (MenuView.Button(R(left+410,797,153,54), "Next")) page = (page + 1) % pages;
        }
    }

    void DrawTradePicker(string partner)
    {
        float s = MenuView.Scale;
        Rect p = Inscription(992, 517);
        Rect R(float x, float y, float w, float h) => new Rect(p.x + x*s, p.y + y*s, w*s, h*s);
        string key = PartnerTrade.PickKey;
        bool asking = PartnerTrade.PickAsking;
        MenuView.Text(R(60,42,872,54), asking ? "Ask " + partner + " for" : "Give to " + partner,
            29*s, MenuView.Gold, true, TextAnchor.MiddleCenter);
        MenuView.Text(R(62,106,868,80), PartnerTrade.Amount(key, PartnerTrade.PickAmount), 43*s, MenuView.Paper, true, TextAnchor.MiddleCenter);
        MenuView.Text(R(65,185,862,50), PartnerTrade.PickMax + " available", 24*s, MenuView.Muted, false, TextAnchor.MiddleCenter);
        if (MenuView.Button(R(97,250,150,62), "−10")) PartnerTrade.Nudge(-10);
        if (MenuView.Button(R(259,250,150,62), "−1")) PartnerTrade.Nudge(-1);
        if (MenuView.Button(R(421,250,150,62), "+1")) PartnerTrade.Nudge(1);
        if (MenuView.Button(R(583,250,150,62), "+10")) PartnerTrade.Nudge(10);
        if (MenuView.Button(R(745,250,150,62), "All")) PartnerTrade.Nudge(PartnerTrade.PickMax);
        MenuView.Text(R(55,326,882,46), PadInput.Active ? "Choose an amount, then confirm." :
            "Left or right adjusts by 1. Up or down adjusts by 10. Enter confirms.",
            21*s, MenuView.Muted, false, TextAnchor.MiddleCenter);
        if (MenuView.Button(R(143,399,322,68), "Cancel")) PartnerTrade.CancelPicker();
        if (MenuView.Button(R(489,399,358,68), asking ? "Send request" : "Give now", true)) PartnerTrade.Confirm(game);
    }
}

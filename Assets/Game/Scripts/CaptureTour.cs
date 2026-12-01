// CaptureTour.cs
// Testing aid. When the game starts with "-capture <folder>", it visits
// each room with the lamp lit, saves a screenshot of each, and quits.
// Example: Pyramid3D.exe -capture C:\temp\shots -screen-fullscreen 0

using System.Collections;
using System.IO;
using UnityEngine;

public class CaptureTour : MonoBehaviour
{
    public string folder;

    public static void StartIfRequested(GameObject host)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-capture")
                host.AddComponent<CaptureTour>().folder = args[i + 1];
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(folder);
        Application.runInBackground = true;
        PlayerController.LookEnabled = false;
        GameController game = GameController.Instance;
        yield return new WaitForSeconds(2f);
        game.TitleOpen = true;
        yield return new WaitForSeconds(0.5f);
        yield return Shot("00-title");
        game.TitleOpen = false;
        yield return new WaitForSeconds(0.5f);
        yield return Shot("00-start");
        yield return new WaitForSeconds(0.5f);

        if (!game.State.Has("lamp")) game.State.inventory.Add("lamp");
        game.GiveWeapon("khopesh");
        game.State.lampOn = true;
        int index = 1;
        foreach (RoomData room in game.Level.rooms)
        {
            Vector3 spot = WorldBuilder.Center(room) + new Vector3(0, 0.2f, -room.depth / 2f + 1.2f);
            game.Player.TeleportTo(spot);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("L" + game.State.level + "-" + index.ToString("00") + "-" + room.id);
            index++;
        }
        // A winding passage, the map, and the explorer in third person.
        RoomData hubRoom = LevelLoader.FindRoom(game.Level, "hub");
        Vector3 west = WorldBuilder.Center(hubRoom) + new Vector3(-hubRoom.width / 2f - 2.5f, 0.2f, 0);
        game.Player.TeleportTo(west);
        game.Player.transform.rotation = Quaternion.Euler(0, -90, 0);
        yield return new WaitForSeconds(1f);
        yield return Shot("80-passage");
        game.MapOpen = true;
        yield return new WaitForSeconds(0.3f);
        yield return Shot("81-map");
        game.MapOpen = false;
        game.Player.ToggleView();
        game.Player.TeleportTo(WorldBuilder.Center(hubRoom) + new Vector3(0, 0.2f, -3f));
        yield return new WaitForSeconds(1f);
        yield return Shot("82-third-person");
        game.Player.ToggleView();

        // A hidden chamber, opened.
        HiddenWall secret = FindAnyObjectByType<HiddenWall>();
        if (secret != null)
        {
            Vector3 into = secret.transform.forward;                 // Points into the chamber.
            Vector3 stand = secret.transform.position - into * 3.2f;
            game.Player.TeleportTo(new Vector3(stand.x, 0.2f, stand.z));
            game.Player.transform.rotation = Quaternion.LookRotation(new Vector3(into.x, 0, into.z));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("83-false-wall");
            secret.Open();
            yield return new WaitForSeconds(3f);
            yield return Shot("84-hidden-chamber");
        }

        // The dungeon stairs and vault, or the flooded grotto (whichever this level has).
        GameObject below = GameObject.Find("Dungeon") ?? GameObject.Find("Flooded grotto");
        if (below != null)
        {
            Transform root = below.transform;
            Vector3[] spots = below.name == "Dungeon"
                ? new[] { new Vector3(0, 0.2f, -3f), new Vector3(0, -2.6f, 9f), new Vector3(0, -5.8f, 15f) }
                : new[] { new Vector3(0, 0.2f, 5.5f), new Vector3(0, -2.6f, 9.5f), new Vector3(0, -2.4f, 21f), new Vector3(0, -1.6f, 24.5f) };
            for (int i = 0; i < spots.Length; i++)
            {
                game.Player.TeleportTo(root.TransformPoint(spots[i]));
                game.Player.transform.rotation = Quaternion.LookRotation(root.forward);
                yield return new WaitForSeconds(1.2f);
                yield return Shot("85-" + below.name.Replace(' ', '-').ToLowerInvariant() + "-" + i);
            }
        }

        // A close look at a Mummy.
        Mummy mummy = FindAnyObjectByType<Mummy>();
        if (mummy != null)
        {
            Vector3 front = mummy.transform.position + mummy.transform.forward * 3f;
            game.Player.TeleportTo(new Vector3(front.x, 0.2f, front.z));
            game.Player.transform.LookAt(new Vector3(mummy.transform.position.x, game.Player.transform.position.y, mummy.transform.position.z));
            yield return new WaitForSeconds(0.6f);
            yield return Shot("90-mummy");
            yield return new WaitForSeconds(2.5f);
            yield return Shot("91-mummy-attack");
        }
        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }

    // Waits for the frame to finish drawing (including the HUD), then saves it.
    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        Destroy(image);
    }
}

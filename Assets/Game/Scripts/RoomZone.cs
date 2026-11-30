// RoomZone.cs
// An invisible box filling a room. When the player walks in, the game
// shows the room's name and description, as the text game did.

using UnityEngine;

public class RoomZone : MonoBehaviour
{
    public string roomId;

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<PlayerController>() != null)
            GameController.Instance.EnterRoom(roomId);
    }
}

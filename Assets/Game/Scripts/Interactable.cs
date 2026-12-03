// Interactable.cs
// Marks an object the player can use by looking at it and pressing E.
// "kind" decides what happens; GameController.Interact does the work.

using UnityEngine;

public enum InteractKind { Item, Ankh, Hotspot, Sealed, Shrine, Shop, Partner }   // Shop: the trader's stall (version 2.8). Partner: the other co-op explorer (2.12).

public class Interactable : MonoBehaviour
{
    public InteractKind kind;
    public string itemName;     // For Item: the item picked up.
    public string hotspotId;    // For Hotspot: which hotspot in the level data.
    public string label;        // Shown in the on-screen prompt.
    public string message;      // For Sealed: text shown when used.
}

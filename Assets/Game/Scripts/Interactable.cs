// Interactable.cs
// Marks an object the player can use by looking at it and pressing E.
// "kind" decides what happens; GameController.Interact does the work.

using UnityEngine;

public enum InteractKind { Item, Ankh, Hotspot, Sealed, Shrine, Shop, Partner, History }   // Shop: the trader's stall (version 2.8). Partner: the other co-op explorer (2.12). History: a history stone (2.17).

public class Interactable : MonoBehaviour
{
    // Registration follows object activation, so collecting an item or changing
    // levels removes it from aiming immediately. Some builders add the
    // collider after this component, so cache it on first use.
    static readonly System.Collections.Generic.List<Interactable> live = new System.Collections.Generic.List<Interactable>();
    internal static System.Collections.Generic.List<Interactable> Active => live;
    Collider shape;
    internal Collider Shape
    {
        get
        {
            if (shape == null) TryGetComponent(out shape);
            return shape;
        }
    }
    void OnEnable() => live.Add(this);
    void OnDisable() => live.Remove(this);

    public InteractKind kind;
    public string itemName;     // For Item: the item picked up.
    public string hotspotId;    // For Hotspot: which hotspot in the level data. For History: the stone's codex id.
    public string label;        // Shown in the on-screen prompt.
    public string message;      // For Sealed: text shown when used.
}

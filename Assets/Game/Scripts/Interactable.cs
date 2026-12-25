// Interactable.cs
// Marks an object the player can use by looking at it and pressing E.
// "kind" decides what happens; GameController.Interact does the work.

using UnityEngine;

public enum InteractKind { Item, Ankh, Hotspot, Sealed, Shrine, Shop, Partner, History, SupplyChest, TrickStone, Cache, Torch, AnubisGate, FloodSeal, Mechanism }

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
    internal int lever = -1, control = -1;
    public string itemName;     // For Item: the item picked up.
    public string hotspotId;    // For Hotspot: which hotspot in the level data. For History: the stone's codex id.
    public string label;        // Shown in the on-screen prompt.
    public string message;      // For Sealed: text shown when used.
}

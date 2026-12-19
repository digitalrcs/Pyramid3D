using UnityEngine;

// The opening and its exit are deterministic geometry on both co-op peers.
// A late join only plays the emergence while the beetle is still at the lip.
internal sealed class ScarabBurrow : MonoBehaviour
{
    internal Vector3 Landing => transform.position + transform.forward * .42f;
}

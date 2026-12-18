using UnityEngine;

// Legacy FBX can load with the torso twisted to the first frame of a take.
// Reconstruct its shirt frame from the three joint sockets on the upper
// chest. Their offsets stay fixed when the shoulders or head rotate.
internal static class SpiritWard
{
    internal static GameObject Attach(CharacterAnimation actor)
    {
        var chest = actor.Bone("spine_03") ?? actor.Bone("chest");
        var neck = actor.Bone("neck_01") ?? actor.Bone("neck");
        if (!chest || !neck) return null;
        var jewel = Models.Spawn("tyet_necklace", actor.transform, Vector3.zero, .91f);
        if (!jewel) return null;
        var left = actor.Bone("clavicle_l");
        var right = actor.Bone("clavicle_r");
        var shirt = actor.transform.rotation;
        if (left && right)
        {
            var spine = neck.position - chest.position;
            var across = right.position - left.position;
            var front = Vector3.Cross(across, spine);
            var seam = (left.position + right.position) * .5f - neck.position;
            if (Vector3.Dot(front, seam) < 0f) front = -front;
            // In the explorer mesh the neck socket sits 4.67 cm forward
            // over 36.66 cm of rise. Cancel that lean in the resting frame.
            if (front.sqrMagnitude > .000001f)
                shirt = Quaternion.LookRotation(front, spine) * Quaternion.Euler(-7.26f, 0, 0);
        }
        jewel.transform.SetPositionAndRotation(neck.position + shirt * new Vector3(0, -.024f, -.013f), shirt);
        jewel.transform.SetParent(chest, true);
        jewel.SetActive(false);
        return jewel;
    }
}

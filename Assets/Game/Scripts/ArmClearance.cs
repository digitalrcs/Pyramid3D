using UnityEngine;

// The walking capsule deliberately fits through narrow openings. Limit the
// animated reach at nearby masonry without enlarging the combat hitbox.
internal sealed class ArmClearance
{
    static readonly Collider[] nearby = new Collider[32];
    readonly Transform root, model, spine, head;
    readonly Arm left, right;
    readonly float shoulderRadius, headRadius, reach;
    Vector3 lean;

    internal ArmClearance(CharacterAnimation actor, bool guardian)
    {
        model = actor.transform;
        root = model.parent;
        spine = actor.Bone("spine");
        head = actor.Bone("head");
        left = new Arm(actor, ".L", false);
        right = new Arm(actor, ".R", guardian);
        shoulderRadius = guardian ? .194f : .131f;
        headRadius = guardian ? .324f : .26f;
        reach = guardian ? 1.85f : 1.34f;
    }

    internal void Pose()
    {
        // Called after the legacy clips sample their unmodified pose.
        // Work in world space so turning in a doorway does not rotate the offset.
        lean = Vector3.MoveTowards(lean, Vector3.zero, 1.8f * Time.deltaTime);
        model.position = root.position + lean;
        Vector3 centre = root.position + Vector3.up * 1.36f;
        int count = Physics.OverlapSphereNonAlloc(centre, reach, nearby,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var wall = nearby[i];
            nearby[i] = null;
            if (wall is CharacterController || wall is MeshCollider { convex: false } ||
                wall.attachedRigidbody || wall.bounds.max.y < centre.y - .67f) continue;
            var contact = wall.ClosestPoint(centre);
            var normal = centre - contact;
            if (normal.sqrMagnitude < .0001f || Mathf.Abs(normal.normalized.y) > .5f) continue;
            normal.y = 0;
            normal.Normalize();
            var plane = new Plane(normal, contact);
            // A wind-up can bring the face farther forward than either
            // shoulder. Take the lean out at the spine, keeping the feet planted.
            Arm.Limit(spine, head.position, plane, headRadius);
            float space = Mathf.Min(plane.GetDistanceToPoint(left.shoulder.position),
                                    plane.GetDistanceToPoint(right.shoulder.position));
            // Include the forward edge of the wrapped robe at mid-stride.
            float push = Mathf.Max(shoulderRadius-space,
                .3f-plane.GetDistanceToPoint(model.position));
            if (push > 0)
            {
                lean = Vector3.ClampMagnitude(lean + normal * push, .32f);
                model.position = root.position + lean;
            }
            left.Fold(plane);
            right.Fold(plane);
        }
    }

    sealed class Arm
    {
        internal readonly Transform shoulder;
        readonly Transform elbow, wrist;
        readonly bool blade;
        readonly Vector3 point, hook;

        internal Arm(CharacterAnimation actor, string side, bool sword)
        {
            shoulder = actor.Bone("upperarm" + side);
            elbow = actor.Bone("forearm" + side);
            wrist = actor.Bone("hand" + side);
            blade = sword;
            if (!blade) return;
            // Bind-pose extremes of the guardian's curved khopesh, measured
            // from the wrist. The authored animation drives them thereafter.
            Vector3 Local(float up, float forward) => wrist.InverseTransformVector(
                actor.transform.TransformVector(new Vector3(0, up, forward)));
            point = Local(.34f, .64f);
            hook = Local(.55f, .44f);
        }

        internal void Fold(Plane wall)
        {
            Limit(shoulder, elbow.position, wall, .117f);
            Limit(elbow, wrist.position, wall, .21f);
            if (!blade) return;
            Limit(wrist, wrist.TransformPoint(point), wall, .09f);
            Limit(wrist, wrist.TransformPoint(hook), wall, .11f);
        }

        // Rotate into the tangent plane instead of scaling or breaking the arm.
        internal static void Limit(Transform joint, Vector3 end, Plane wall, float clearance)
        {
            if (wall.GetDistanceToPoint(end) >= clearance) return;
            Vector3 bone = end - joint.position;
            float length = bone.magnitude;
            if (length < .001f) return;
            float depth = Mathf.Clamp(clearance - wall.GetDistanceToPoint(joint.position), -length, length);
            var tangent = Vector3.ProjectOnPlane(bone, wall.normal);
            if (tangent.sqrMagnitude < .0001f) tangent = Vector3.down;
            var safe = wall.normal * depth + tangent.normalized * Mathf.Sqrt(Mathf.Max(0, length*length-depth*depth));
            joint.rotation = Quaternion.FromToRotation(bone, safe) * joint.rotation;
        }
    }
}

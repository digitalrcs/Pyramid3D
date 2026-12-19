using UnityEngine;

// The two meshes share a frame but turn about their own local pivots.
// Drive them only after a round was actually spent, including in mirrors.
internal sealed class RevolverAction : MonoBehaviour
{
    Transform hammer, cylinder;
    Quaternion hammerRest, drumRest;
    int index;
    float start;

    public static void Install(GameObject model)
    {
        var hammer = model.transform.Find("HammerArm");
        var drum = model.transform.Find("ChamberWheel");
        if (!hammer || !drum) return;
        var action = model.AddComponent<RevolverAction>();
        action.hammer = hammer;
        action.cylinder = drum;
        action.hammerRest = hammer.localRotation;
        action.drumRest = drum.localRotation;
        action.enabled = false;
    }

    public static void Fire(GameObject model)
    {
        if (model && model.TryGetComponent<RevolverAction>(out var action))
        {
            action.start = Time.time;
            action.index = action.index % 6 + 1;
            action.enabled = true;
            action.Pose(0);
        }
    }

    void Pose(float t)
    {
        float cock = Mathf.SmoothStep(0,1, Mathf.InverseLerp(.026f,.135f,t))
                   - Mathf.SmoothStep(0,1, Mathf.InverseLerp(.17f,.24f,t));
        float advance = Mathf.SmoothStep(0,1, Mathf.InverseLerp(.058f,.209f,t));
        hammer.localRotation = Quaternion.AngleAxis(-36 * cock, Vector3.right) * hammerRest;
        cylinder.localRotation = Quaternion.AngleAxis((index-1+advance)*60,Vector3.forward) * drumRest;
    }

    void LateUpdate()
    {
        float t = Time.time - start;
        Pose(t);
        if (t >= .24f) enabled = false;
    }
}

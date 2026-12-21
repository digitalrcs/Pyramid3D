// CharacterAnimation.cs
// Plays the keyframed animations made in Blender (ArtSource/rig_player.py and
// rig_enemies.py) on a rigged character, using Unity's simple "legacy"
// Animation component. Looping moves (idle, walk, run) blend into each other;
// one-off moves (attack, hit, death) play once and then hand back to the loop.
//
// Clip names come from the Blender action names. FBX files sometimes add a
// prefix such as "Rig|walk", so names are matched on their last part.

using System.Collections.Generic;
using UnityEngine;

public class CharacterAnimation : MonoBehaviour
{
    Animation player;
    readonly Dictionary<string, string> clips = new Dictionary<string, string>();   // short name -> real clip name
    string loop = "";
    string oneShot = "";
    float oneShotEnds;
    bool holding;

    // Finds the Animation component on a spawned model. Returns null if the model has no clips.
    public static CharacterAnimation Attach(GameObject model)
    {
        if (model == null) return null;
        Animation animation = model.GetComponentInChildren<Animation>();
        if (animation == null || animation.GetClipCount() == 0) return null;
        CharacterAnimation result = model.AddComponent<CharacterAnimation>();
        result.player = animation;
        foreach (AnimationState state in animation)
        {
            string name = state.name;
            int bar = Mathf.Max(name.LastIndexOf('|'), name.LastIndexOf('/'));
            string shortName = (bar >= 0 ? name.Substring(bar + 1) : name).ToLowerInvariant();
            result.clips[shortName] = name;
        }
        // Re-enabling a parked actor must not let an FBX's default take
        // replace the explicitly selected idle or movement loop.
        animation.playAutomatically = false;
        animation.cullingType = AnimationCullingType.AlwaysAnimate;
        return result;
    }

    public bool Has(string name) => clips.ContainsKey(name);

    // The first of several names that exists (e.g. "attack" or "attack_light").
    public string First(params string[] names)
    {
        foreach (string name in names) if (Has(name)) return name;
        return null;
    }

    public float Length(string name) => Has(name) ? player[clips[name]].length : 0f;

    // A looping move. Ignored while a one-off move is still playing.
    public void Loop(string name, float fade = 0.25f, float speed = 1f)
    {
        if (!Has(name)) return;
        AnimationState state = player[clips[name]];
        state.speed = speed;
        if (Busy || loop == name) return;
        loop = name;
        state.wrapMode = WrapMode.Loop;
        player.CrossFade(clips[name], fade);
    }

    // A one-off move. "hold" keeps the last pose (blocking, drawing the bow, death).
    public void Play(string name, float fade = 0.1f, float speed = 1f, bool hold = false)
    {
        if (!Has(name)) return;
        AnimationState state = player[clips[name]];
        state.wrapMode = hold ? WrapMode.ClampForever : WrapMode.Once;
        state.speed = speed;
        player.CrossFade(clips[name], fade, PlayMode.StopSameLayer);
        state.time = 0f;
        oneShot = name;
        holding = hold;
        oneShotEnds = Time.time + state.length / Mathf.Max(0.01f, speed);
        loop = "";
    }

    // A defeated witness becomes a permanent, motionless piece of scenery.
    public void FreezePose(string name)
    {
        if (!clips.TryGetValue(name, out string clip)) return;
        player.Stop();
        player.enabled = false;
        player.GetClip(clip).SampleAnimation(player.gameObject, 0f);
        enabled = false;
    }

    // Ends a held pose (for example, lowering the guard).
    public void Release(string name)
    {
        if (oneShot == name) { oneShot = ""; holding = false; loop = ""; }
    }

    public bool Busy => oneShot != "" && (holding || Time.time < oneShotEnds);
    public string Current => Busy ? oneShot : loop;

    void OnEnable()
    {
        if (player && !Busy && clips.TryGetValue(loop, out string clip))
        {
            player[clip].wrapMode = WrapMode.Loop;
            player.Play(clip);
        }
    }

    void Update()
    {
        if (oneShot != "" && !holding && Time.time >= oneShotEnds) oneShot = "";
    }

    // A bone by name anywhere in the model (for attaching weapons to a hand).
    public Transform Bone(string name)
    {
        foreach (Transform child in GetComponentsInChildren<Transform>())
            if (child.name == name || child.name.EndsWith(":" + name)) return child;
        return null;
    }
}

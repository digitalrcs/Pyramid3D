#if PYRAMID_QA
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckCombatArt()
    {
        Require(StartExpedition(1), "Start combat inspection");
        LoadLevel(5);
        yield return new WaitForSeconds(.8f);
        Mummy.Frozen = true;
        PlayerController.LookEnabled = false;
        State.lampOn = true;
        var spot = WorldBuilder.Center(LevelLoader.FindRoom(Level,"hub"));
        var oldGore = Settings.Current.gore;
        var baked = new Mesh();
        var vertices = new List<Vector3>();
        var wall = Shapes.Part(PrimitiveType.Cube, "Test screen", View.root, spot,
            new Vector3(4,3,.4f), Art.Stone(), true);
        wall.SetActive(false);
        try
        {
            WatchFrom(spot + Vector3.forward*2.8f, spot + Vector3.up*1.45f);
            yield return new WaitForSeconds(.5f);
            foreach (int level in new[] {0,1,2})
            {
                Settings.Current.gore = level;
                var bat = Mummy.Spawn(spot, View.root, "hub", 1, EnemyKind.Bat);
                var wings = bat.transform.GetChild(0);
                var at = wings.position = spot + Vector3.up*1.17f;
                int kills = State.levelKills;
                bat.TakeHit(1000, Player.transform.position, true, "shotgun");
                var burst = GameObject.Find("Bat burst");
                Require(bat.IsDead && !wings.gameObject.activeSelf && burst &&
                    (burst.transform.position-at).sqrMagnitude<.001f, "Bat bursts at dive height, carnage " + level);
                yield return new WaitForSeconds(.074f);
                var count=burst.GetComponent<ParticleSystem>().particleCount;
                Require(count>10, $"Carnage {level}: {count} fragments");
                bat.TakeHit(1000, Player.transform.position, true, "shotgun");
                Require(State.levelKills==kills+1,"Each bat counts as exactly one kill");
                ReviewFrame("bat-burst-"+level);
                yield return new WaitForSeconds(1.25f);
                Require(!bat && !burst, "No lingering bat or emitter");
            }
            float deepest = 0;
            foreach (var kind in new[] {EnemyKind.Mummy, EnemyKind.Guardian})
            {
                var enemy = Mummy.Spawn(spot, View.root, "hub", 1, kind);
                var actor = enemy.GetComponentInChildren<CharacterAnimation>();
                var rig = actor.GetComponentInChildren<Animation>();
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                var capsule = enemy.GetComponent<CharacterController>();
                Require(rig && skin && actor.Has("attack"), "Animated combatant " + kind);
                float distance = capsule.radius - capsule.skinWidth + .005f;
                wall.SetActive(true);
                float worst = 0;
                string finding = "";
                foreach (float degrees in new[] { -90f, 90f, -60f, 60f, -45f, 45f, -30f, 30f, 0f, 135f, -135f, 180f })
                {
                    var rot = Quaternion.Euler(0, degrees, 0);
                    var toward = rot * Vector3.forward;
                    wall.transform.SetPositionAndRotation(spot+Vector3.up*1.5f+toward*(distance+.2f), rot);
                    Physics.SyncTransforms();
                    foreach (var clip in new[] {"idle", "walk", "attack", "hit"})
                    {
                        actor.Play(clip, 0, 0, true);
                        int samples = clip == "attack" ? 16 : 4;
                        for (int i=0; i<samples; i++)
                        {
                            foreach (AnimationState state in rig)
                                if (state.enabled) state.normalizedTime = (float)i / samples;
                            rig.Sample();
                            yield return new WaitForEndOfFrame();
                            // Measure the rendered skin (including the blade), not capsule proxies.
                            skin.BakeMesh(baked);
                            baked.GetVertices(vertices);
                            var space = skin.transform.localToWorldMatrix;
                            foreach (var v in vertices)
                            {
                                var d = space.MultiplyPoint3x4(v)-spot;
                                if (d.y < .72f) continue;
                                float depth = Vector3.Dot(d,toward)-distance;
                                if (depth <= worst) continue;
                                worst = depth;
                                finding = $"{clip} step {i} wall {degrees} at {d:F3}";
                            }
                            yield return null;
                        }
                    }
                }
                // The lip of a doorway is a finite corner. Move the edge
                // along each shoulder while the arm passes the opening.
                foreach (float side in new[] { -1f, 1f })
                {
                    var rot=Quaternion.Euler(0,side*90,0);
                    WatchFrom(spot+Vector3.forward*2.9f-Vector3.right*side*.42f, spot+Vector3.up*1.44f);
                    actor.Play("attack",0,0,true);
                    for (int i=0; i<24; i++)
                    {
                        float edge=Mathf.Lerp(.32f,-.27f,i/23f);
                        var end=spot+new Vector3(side*(distance+.2f),1.5f,edge-2);
                        wall.transform.SetPositionAndRotation(end,rot);
                        Physics.SyncTransforms();
                        foreach (AnimationState state in rig)
                            if (state.enabled) state.normalizedTime=i/24f;
                        rig.Sample();
                        yield return new WaitForEndOfFrame();
                        skin.BakeMesh(baked);
                        baked.GetVertices(vertices);
                        var space=skin.transform.localToWorldMatrix;
                        foreach(var v in vertices)
                        {
                            var d=space.MultiplyPoint3x4(v)-spot;
                            if(d.y<.72f) continue;
                            float depth=Mathf.Min(side*d.x-distance,edge-d.z);
                            if(depth<=worst) continue;
                            worst=depth;
                            finding=$"door edge {side} step {i} at {d:F3}";
                        }
                        if(i==18) ReviewFrame($"jamb-{kind}-{(side<0?"left":"right")}");
                        yield return null;
                    }
                }
                Debug.Log($"[Contact] {kind} max intrusion {worst:F4} m {finding}");
                deepest = Mathf.Max(worst,deepest);
                wall.transform.SetPositionAndRotation(spot+Vector3.up*1.5f+Vector3.forward*.72f,Quaternion.identity);
                WatchFrom(spot+Vector3.forward*1.45f,spot+Vector3.up*1.35f);
                Physics.SyncTransforms();
                State.health = State.maxHealth;
                DevConsole.God = false;
                enemy.TestGuardianBlow(this,false);
                Require(State.health==State.maxHealth,kind+" swing blocked by cover");
                wall.SetActive(false);
                Physics.SyncTransforms();
                enemy.TestGuardianBlow(this,false);
                Require(State.health < State.maxHealth,kind+" can hit in the open");
                enemy.gameObject.SetActive(false);
                Destroy(enemy.gameObject);
                WatchFrom(spot+Vector3.forward*2.8f,spot+Vector3.up*1.45f);
                yield return new WaitForSeconds(1.5f);
            }
            Require(deepest < .005f, $"Skin clears masonry (worst intrusion {deepest:F4} m)");
        }
        finally
        {
            Mummy.Frozen = false;
            Settings.Current.gore = oldGore;
            Destroy(baked);
            Destroy(wall);
        }
    }
}
#endif

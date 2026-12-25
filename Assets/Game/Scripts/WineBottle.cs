using System.Collections.Generic;
using UnityEngine;

// One physical bottle per floor. The host sweeps its arc against scenery
// and explorers. A guest only draws the flight and the confirmed impact.
internal sealed class WineBottle : MonoBehaviour
{
    static readonly Vector3 Gravity = new(0,-9.81f,0);
    static readonly Color Wine = new(.26f,.032f,.088f);
    readonly RaycastHit[] hits = new RaycastHit[24];
    LevelView floor;
    Vector3 velocity, source;
    float damage, age;
    bool visual, gone;
    Transform glass;

    internal static void Throw(LevelView view, Mummy king, Vector3 from, Vector3 target)
    {
        Vector3 delta = target-from;
        float duration = Mathf.Clamp(Vector3.ProjectOnPlane(delta,Vector3.up).magnitude/10.65f,.47f,1.24f);
        var speed = delta/duration-Gravity*(duration*.5f);
        var shot = Launch(view,from,speed,false);
        shot.source = king.transform.position;
        shot.damage = 13*king.strength;
        if(Coop.IsHost && Coop.Active)shot.Share();
    }

    internal void Share()
    {
        var p=transform.position;
        Coop.Send("BOTTLE",p.x,p.y,p.z,velocity.x,velocity.y,velocity.z);
    }

    internal static WineBottle Launch(LevelView view,Vector3 p,Vector3 v,bool puppet)
    {
        if(view.vintage)Destroy(view.vintage.gameObject);
        var shot = Shapes.Root("Thrown wine",view.root,p).AddComponent<WineBottle>();
        shot.glass = MikhailModel.Load().Bottle(shot.transform);
        var king = view.mikhail;
        if(king&&!king.IsDead)
        {
            shot.glass.rotation=king.Festival.Tilt;
            king.Festival.Released();
        }
        shot.velocity=v;
        shot.visual=puppet;
        shot.floor=view;
        Sound.PlayAt("flask_throw",p,.71f,.04f);
        return view.vintage=shot;
    }

    void Update()
    {
        var g=GameController.Instance;
        if(g==null||g.View!=floor||gone||Mummy.Frozen||g.Paused&&!Coop.Active)return;
        float dt=Time.deltaTime;
        age+=dt;
        var from=transform.position;
        var delta=velocity*dt+Gravity*(.5f*dt*dt);
        velocity+=Gravity*dt;
        glass.Rotate(Vector3.right,dt*588f,Space.Self);
        if(visual)
        {
            if(age>3||!Coop.Active){Destroy(gameObject);return;}
            transform.position=from+delta;
            return;
        }
        if(delta.sqrMagnitude<.0000001f)return;
        int count=Physics.SphereCastNonAlloc(from,.099f,delta.normalized,hits,delta.magnitude,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        int first=-1;
        for(int i=0;i<count;i++)
        {
            var hit=hits[i];
            if (first>=0&&hits[first].distance<=hit.distance)continue;
            if (hit.collider.GetComponentInParent<Mummy>())continue;
            first=i;
        }
        if(first<0)
        {
            transform.position=from+delta;
            if(age>3.8f)Burst(transform.position,Vector3.up);
            return;
        }
        var impact=hits[first];
        if(impact.collider.GetComponentInParent<PlayerController>()==g.Player)
        {
            if(g.DeathTimer<=0)g.Player.ReceiveHit(damage,source,false,null);
        }
        else if(Coop.Active && Coop.IsHost && Coop.Partner && !Coop.Partner.Fallen &&
            impact.collider.GetComponentInParent<RemoteExplorer>()==Coop.Partner)
            Coop.Send("HURT",damage,source.x,source.y,source.z,0);
        Burst(impact.point,impact.normal);
    }

    internal void Burst(Vector3 point,Vector3 normal)
    {
        if(gone)return;
        gone=true;
        if(!visual&&Coop.IsHost&&Coop.Active)
            Coop.Send("BURST",point.x,point.y,point.z,normal.x,normal.y,normal.z);
        var look=MikhailModel.Load().Wine;
        var glassFinishes=new List<Material>();
        foreach(var paint in look)
            if (paint.name.Contains("glass") || paint.name.Contains("gilding"))glassFinishes.Add(paint);
        if(glassFinishes.Count==0)glassFinishes.Add(look[0]);
        // Use curved, thin shards and a splash of burgundy. Restore the world
        // random stream so the visual effects can't change gameplay.
        var saved=Random.state;
        var p=point+normal*.074f;
        Debris.Scatter(Stuff.Clay,new Bounds(p,Vector3.one*.127f),point-normal*.195f,12,.095f,glassFinishes,.83f,2.6f);
        Blood.Spray(p,normal,Wine,8,1.4f);
        Random.state=saved;
        Sound.PlayAt("jar_break",point,.75f,.11f);
        floor.vintage=null;
        Destroy(gameObject);
    }
}

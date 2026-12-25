using System.Collections.Generic;
using UnityEngine;

// A single wanderer uses the open corridors joined to the hub. A door with
// a puzzle, trap, crossing or combat seal cannot be part of this circuit.
internal sealed class RoyalTour
{
    readonly List<Route> roads;
    readonly Transform actor;
    readonly LevelData level;
    readonly Queue<Vector3> waypoints = new();
    readonly Collider[] blockers = new Collider[16];
    readonly RaycastHit[] line = new RaycastHit[16];
    int current, direction, choice;
    bool interrupted;
    float blocked, pause, previous;
    internal int Crossings { get; private set; }
    internal Route Road => roads[current];
    static bool Allowed(string id) => id is not ("camp" or "gate" or "x-levers" or "x-treasury" or "x-guard" or "x-vault");
    static Vector3 Ground(Route r,int n) => Layout.CellCentre(r.line[n],r.floor[r.line[n]]);

    internal static void Install(LevelData map, LevelView view, int seed)
    {
        WorldKeys.Area = "festival";
        if(GameController.Instance.State.peaceful)
        {
            WorldKeys.Enemy(++Mummy.NextNet,EnemyKind.Mikhail);
            return;
        }
        var open=new List<Route>();
        foreach(var r in Layout.Routes)
            if(!r.straight && !r.DeepStair && r.line.Count>=6 && Allowed(r.a.room) && Allowed(r.b.room) &&
                string.IsNullOrEmpty(r.exit.requiresFlag)) open.Add(r);
        // A custom layout with every passage sealed must still load and
        // reserve the same network id for both explorers.
        if(open.Count==0)
        {
            WorldKeys.Enemy(++Mummy.NextNet,EnemyKind.Mikhail);
            Debug.LogWarning("[Festival] No open route on floor "+map.number);
            return;
        }
        // Start on a broad, quiet stretch off the main hall. Walk towards
        // the junction first and choose a different exit on the next visit.
        var sentries=view.root.GetComponentsInChildren<ExtraEncounters>();
        int road=0,high=int.MinValue;
        for(int k=0;k<open.Count;k++)
        {
            var r=open[k];
            int score=Mathf.Min(40,r.line.Count)+(r.a.room=="hub"||r.b.room=="hub"?80:0);
            foreach(var posted in sentries)if(posted.Passage==r)score-=16;
            if(score>high){high=score;road=k;}
        }
        var route=open[road];
        int dir=route.a.room=="hub"?-1:1, start=route.line.Count/2;
        float best=float.MinValue;
        for(int i=2;i<route.line.Count-2;i++)
        {
            Vector3 point=Ground(route,i);
            float margin=16;
            foreach(var m in sentries)margin=Mathf.Min(margin,(point-m.transform.position).sqrMagnitude);
            float score=margin-.19f*Mathf.Abs(i-route.line.Count*.5f);
            if(score>best){best=score;start=i;}
        }
        var saved=Random.state;
        var king=Mummy.Spawn(Ground(route,start),view.root,"festival",map.mummyStrength,EnemyKind.Mikhail);
        Random.state=saved;
        king.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(Ground(route,start+dir)-king.transform.position,Vector3.up));
        king.Festival.Reset();
        king.Tour=new RoyalTour(map,king.transform,open,road,dir,seed);
        king.Tour.Follow(start+dir);
        view.mikhail=king;
    }

    RoyalTour(LevelData map,Transform root,List<Route> roads,int start,int dir,int seed)
    {
        level=map;actor=root;this.roads=roads;current=start;direction=dir;choice=seed & 255;
    }
    // Snap the entry to a full metre inside the wall. A shallower goal
    // rounds to the half-metre fringe that the search excludes for shoulders.
    static Vector3 Into(Door d) => d.face-d.outward*(Layout.WallThickness+1f);
    void Follow(int from)
    {
        var road=Road;
        for(int i=from;i>=0&&i<road.line.Count;i+=direction)
            waypoints.Enqueue(Ground(road,i));
        waypoints.Enqueue(Into(direction>0 ? road.b : road.a));
        previous=999;
    }
    bool Clear(Vector3 p)
    {
        int n=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*.49f,p+Vector3.up*1.59f,.435f,blockers,~0,QueryTriggerInteraction.Ignore);
        for(int i=0;i<n;i++)
            if (!blockers[i].GetComponent<CharacterController>() && !blockers[i].GetComponentInParent<RemoteExplorer>()) return false;
        return n<blockers.Length;
    }
    bool StraightLine(Vector3 end)
    {
        var at=actor.position;
        var step=Vector3.ProjectOnPlane(end-at,Vector3.up);
        if(step.sqrMagnitude<.08f)return true;
        int n=Physics.CapsuleCastNonAlloc(at+Vector3.up*.49f,at+Vector3.up*1.59f,.435f,
            step.normalized,line,step.magnitude,~0,QueryTriggerInteraction.Ignore);
        for(int i=0;i<n;i++)
        {
            var item=line[i].collider;
            if(!item.GetComponent<CharacterController>()&&!item.GetComponentInParent<RemoteExplorer>())return false;
        }
        return n<line.Length;
    }

    // Search the small current chamber on demand. A half-metre grid fits
    // between a pier and a sarcophagus. The controller still owns every step.
    bool Through(RoomData room,Vector3 exit)
    {
        if(StraightLine(exit)){waypoints.Enqueue(exit);return true;}
        Vector3 c=WorldBuilder.Center(room);
        Vector2Int Cell(Vector3 p) => new(Mathf.RoundToInt((p.x-c.x)*2),Mathf.RoundToInt((p.z-c.z)*2));
        Vector3 At(Vector2Int q) => c+new Vector3(q.x*.5f,0,q.y*.5f);
        var todo=new Queue<Vector2Int>();
        var parent=new Dictionary<Vector2Int,Vector2Int>();
        var begin=Cell(actor.position);
        var end=Cell(exit);
        todo.Enqueue(begin);parent[begin]=begin;
        var dirs=new[]{Vector2Int.right,Vector2Int.up,Vector2Int.left,Vector2Int.down};
        while(todo.Count>0)
        {
            var at=todo.Dequeue();
            if(at==end)
            {
                var reverse=new Stack<Vector3>();
                for(var k=at;k!=begin;k=parent[k])reverse.Push(At(k));
                while(reverse.Count>0)waypoints.Enqueue(reverse.Pop());
                return true;
            }
            foreach(var step in dirs)
            {
                var k=at+step;
                if(Mathf.Abs(k.x)>room.width-1.4f||Mathf.Abs(k.y)>room.depth-1.4f||parent.ContainsKey(k))continue;
                parent[k]=at;
                if(Clear(At(k)))todo.Enqueue(k);
            }
        }
        return false;
    }

    void Junction(RoomData room)
    {
        int next=current;
        for(int i=0;i<roads.Count;i++)
        {
            int n=(choice+i)%roads.Count;
            if(n==current)continue;
            if(roads[n].a.room==room.id || roads[n].b.room==room.id){next=n;choice=n+1;break;}
        }
        if(next==current)
        {
            // At a dead end, enter the chamber before returning to the hall.
            Vector3 centre=WorldBuilder.Center(room);
            if((actor.position-centre).sqrMagnitude>7 && Clear(centre))Through(room,centre);
        }
        var road=roads[next];
        var door=road.a.room==room.id?road.a:road.b;
        if(waypoints.Count>0)
        {
            var path=waypoints.ToArray();
            if(path.Length==1)waypoints.Enqueue(actor.position);
            for(int i=path.Length-2;i>=0;i--) waypoints.Enqueue(path[i]);
            waypoints.Enqueue(Into(door));
        }
        else if(!Through(room,Into(door)))
        {
#if PYRAMID_QA
            if(RunOptions.Has("-tourlog"))Debug.Log($"[Tour] No passage in {room.id} from {actor.position} to {Into(door)} through {road.a.room}-{road.b.room}");
#endif
            pause=.62f; return;
        }
        direction=road.a.room==room.id?1:-1;
        current=next;
        Follow(direction>0?0:Road.line.Count-1);
        Crossings++;
#if PYRAMID_QA
        if(RunOptions.Has("-tourlog")) Debug.Log("[Circuit] "+room.id+" "+actor.position+" to "+road.a.room+"-"+road.b.room+" of "+roads.Count);
#endif
    }

    internal bool MayHunt(Vector3 p)
    {
        var room=QuestItems.RoomAt(level,p);
        if(room!=null)
        {
            foreach(var r in roads)if(r.a.room==room.id||r.b.room==room.id)return true;
            return false;
        }
        var cell=Layout.Cell(p);
        foreach(var r in roads)
        {
            if(r.floor.TryGetValue(cell,out float y)&&Mathf.Abs(p.y-y)<2)return true;
            // Layout removes these squares from r.floor because the room
            // supplies the stone under the doorway, a full metre deep.
            if(r.open.Contains(cell))
            {
                Vector3 at=p-r.a.face, bt=p-r.b.face;
                if(Mathf.Abs(at.y)<2&&at.sqrMagnitude<11 || Mathf.Abs(bt.y)<2&&bt.sqrMagnitude<11)return true;
            }
        }
        return false;
    }
    internal void Interrupt()=>interrupted=true;
    void Rejoin()
    {
        interrupted=false;blocked=0;waypoints.Clear();
        var room=QuestItems.RoomAt(level,actor.position);
        if(room!=null&&MayHunt(actor.position)){Junction(room);return;}
        int index=0;
        float nearest=float.MaxValue;
        for(int k=0;k<roads.Count;k++)
            for(int i=0;i<roads[k].line.Count;i++)
            {
                float d=(actor.position-Ground(roads[k],i)).sqrMagnitude;
                if(d<nearest){nearest=d;index=i;current=k;}
            }
        Follow(index);
    }

    internal Vector3 Step(float dt)
    {
        if(pause>0){pause-=dt;return default;}
        if(interrupted)Rejoin();
        while(waypoints.Count>0)
        {
            var step=waypoints.Peek()-actor.position;
            step.y=0;
            float dist=step.magnitude;
            if(dist<.305f){waypoints.Dequeue();previous=999;blocked=0;continue;}
            blocked=dist>previous-dt*.11f?blocked+dt:0;
            previous=dist;
            if(blocked>1.84f)
            {
#if PYRAMID_QA
                if(RunOptions.Has("-tourlog"))
                {
                    var obstacles=Physics.OverlapSphere(actor.position+Vector3.up*.85f,.76f,~0,QueryTriggerInteraction.Ignore);
                    Debug.Log("[Circuit] blocked at "+actor.position+" on way to "+waypoints.Peek()+" near "+string.Join(",",System.Array.ConvertAll(obstacles,c=>c.name)));
                }
#endif
                direction=-direction;
                interrupted=true;
                pause=.3f;
                return default;
            }
            var drift=blocked>.32f?Vector3.Cross(Vector3.up,step.normalized)*.8f:Vector3.zero;
            return (step.normalized+drift).normalized*(1.07f+.11f*Mathf.Sin(Time.time*4.47f));
        }
        var chamber=QuestItems.RoomAt(level,actor.position);
        if(chamber!=null&&MayHunt(actor.position))Junction(chamber);
        else Rejoin();
        return default;
    }
}

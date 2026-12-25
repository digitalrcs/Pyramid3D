using UnityEngine;

// Mikhail shares pursuit, attack slots, cover checks, melee, armour and the
// expedition kill ledger with the other enemies. He alone has a festival tour.
public partial class Mummy
{
    internal Mikhail Festival { get; private set; }
    internal RoyalTour Tour;
    float searching;
    internal float RoyalWind => state == State.WindUp ? Mathf.Max(0, windUpTimer) : 0;
    internal float RoyalStun => state == State.Stunned ? Mathf.Max(0,stunTimer) : 0;

    bool FestivalStep(float distance, Vector3 toPlayer)
    {
        var dt=Time.deltaTime;
        if (state == State.Stunned) return false;
        bool allowed=Tour != null && Tour.MayHunt(hunted.position);
        bool visible=allowed && distance<stats.wake && CanSee(hunted);
        if (visible) searching=2.1f;
        else searching-=dt;
        // A bottle already released is its own object. Breaking contact before
        // release cancels a throw into camp, a sealed room or a stairwell.
        if (!allowed || distance>21 || (state==State.Chasing && searching<=0))
        {
            if (state!=State.Dormant)
            {
                state=State.Dormant;
                Festival.casting=false;
                Festival.SipTime=0;
                windUpTimer=0;
                knockback=Vector3.zero;
                sightTimer=stuckTime=sidestepTimer=0;
                Tour?.Interrupt();
            }
        }
        if (state==State.Dormant)
        {
            if (visible) Wake();
            else
            {
                var stride=Tour?.Step(dt) ?? Vector3.zero;
                lastWalking=stride.sqrMagnitude>.01f;
                FaceToward(stride,6.35f);
                Walk(stride);
                Animate(lastWalking,0);
                return true;
            }
        }
        if (Festival.Drinking)
        {
            lastWalking=false;
            FaceToward(toPlayer,4.2f);
            Walk(Vector3.zero);
            Animate(false,0);
            return true;
        }
        return false;
    }

    bool StartThrow(bool clear, float distance)
    {
        rangedTimer-=Time.deltaTime;
        if (!clear||distance<3.45f||rangedTimer>0||!Festival.Carrying||!CanSee(hunted)||
            GameController.Instance.View.vintage) return false;
        // Lock the shot here. The player has the entire tell and the flight
        // time to sidestep. No target tracking during the throwing animation.
        Festival.casting=true;
        Festival.AimAt(hunted.position+Vector3.up*1.12f);
        state=State.WindUp;
        windUpTimer=Mikhail.Windup;
        lastWalking=false;
        Animate(false,0);
        Sound.PlayAt("dial_click",Festival.Bottle,.41f,.14f);
        return true;
    }

    void RaiseBottle()
    {
        var locked=Festival.Aim-transform.position;
        locked.y=0;
        FaceToward(locked,5.8f);
        Animate(false,1-Mathf.Clamp01(windUpTimer/Mikhail.Windup));
        if(windUpTimer>0)return;
        state=State.Chasing;
        attackTimer=Mikhail.Recovery;
        rangedTimer=4.8f;
        Festival.casting=false;
        if(!Festival.Carrying)return;
        var origin=Festival.Bottle;
        // A corner or column can obstruct the arm itself. Never create a
        // projectile outside the room on the far side of that obstruction.
        var shoulder=transform.position+Vector3.up*1.55f;
        if(Physics.Linecast(shoulder,origin,out var wall,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
            && !wall.collider.transform.IsChildOf(transform))
            origin=wall.point + wall.normal*.12f;
        WineBottle.Throw(GameController.Instance.View,this,origin,Festival.Aim);
    }

    internal void PoseFestival(float cast,float time,float toast,float stagger)
    {
        if (Festival==null||IsDead) return;
        Festival.casting=cast>.5f;
        windUpTimer=Mathf.Clamp(time,0,Mikhail.Windup);
        Festival.SipTime=toast;
        stunTimer=Mathf.Clamp(stagger,0,3);
    }
}

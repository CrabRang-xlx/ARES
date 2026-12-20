using UnityEngine;
using EpochOfWar.Core;
namespace EpochOfWar.Combat
{
 public sealed class SiegeLock:MonoBehaviour,IInteractiveMechanism,IShootableTarget
 {
    public ShootableRopeDrawbridge bridge;
    public Sprite open;
    public WeakPointTag MechanismTag=>WeakPointTag.ChainAnchor;
    public SiegeProgress counterweight;
    Sprite original;
    void Awake(){original=GetComponent<SpriteRenderer>().sprite;}
    public void ResetLock(){GetComponent<SpriteRenderer>().sprite=original;enabled=true;}
    public bool IsShootableActive=>bridge?bridge.IsShootableActive:counterweight && counterweight.Active && enabled;
    public bool CanTrigger(MechanismTriggerKind kind)=>IsShootableActive;
    public bool TriggerMechanism(MechanismTriggerKind kind,Vector2 p,Vector2 d,GameObject source)=>OnShotByHeroArrow(p,d,source);
    public bool OnShotByHeroArrow(Vector2 p,Vector2 d,GameObject source){
        if(bridge)return bridge.OnShotByHeroArrow(p,d,source);
        if(!IsShootableActive)return false;
        if(!counterweight.BreakGun())return false;GetComponent<SpriteRenderer>().sprite=open;enabled=false;return true;
    }
    void Update(){if(bridge && bridge.IsLowered){GetComponent<SpriteRenderer>().sprite=open;enabled=false;}}
 }
}

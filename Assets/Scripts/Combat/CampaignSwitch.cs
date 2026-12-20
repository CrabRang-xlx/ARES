using EpochOfWar.Core;
using UnityEngine;
namespace EpochOfWar.Combat
{
 public sealed class CampaignSwitch : MonoBehaviour, IShootableTarget, IInteractiveMechanism
 {
    public CampaignField owner;
    public int action;
    public Sprite released;
    public bool IsShootableActive => enabled && owner.CanUse(action);
    public WeakPointTag MechanismTag => WeakPointTag.ChainAnchor;
    public bool CanTrigger(MechanismTriggerKind trigger)=>IsShootableActive;
    public bool OnShotByHeroArrow(Vector2 point,Vector2 direction,GameObject shooter)
        =>TriggerMechanism(MechanismTriggerKind.CrossbowShot,point,direction,shooter);
    public bool TriggerMechanism(MechanismTriggerKind trigger,Vector2 point,Vector2 direction,GameObject source)
    {
        if(!IsShootableActive)return false;
        owner.Operate(action);
        if(released)GetComponent<SpriteRenderer>().sprite=released;
        enabled=false;
        return true;
    }
 }
}

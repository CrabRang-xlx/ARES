using UnityEngine;
namespace EpochOfWar.Combat
{
    // Each attacker owns its own impact zones. Their clocks use scaled game time.
    public sealed class AttackCue
    {
        SpriteRenderer view;
        Sprite[] frames;
        float start,end;
        public bool Visible=>view && view.enabled;
        public void Clear(){if(view)view.enabled=false;}
        public void Show(Transform owner,Sprite[] sprites,float x,float y,float width,float duration,bool left=false,int layer=8)
        {
            if(!view){
                view=new GameObject("Impact preview").AddComponent<SpriteRenderer>();
                view.transform.SetParent(owner,false);
                view.sortingLayerName="Play";
            }
            view.sortingOrder=layer;
            view.transform.position=new Vector3(x,y,0);
            view.transform.localScale=new Vector3(width/(sprites[0].bounds.size.x*Mathf.Abs(owner.lossyScale.x)),1,1);
            view.flipX=left;
            frames=sprites;start=Time.time;end=start+duration;
            view.enabled=true;Tick();
        }
        public void Tick(){
            if(!Visible)return;
            float t=Mathf.InverseLerp(start,end,Time.time);
            view.sprite=frames[Mathf.Min(frames.Length-1,(int)(t*frames.Length))];
            view.color=Color.Lerp(Color.white,new Color(1,.36f,.14f),t);
        }
    }
}

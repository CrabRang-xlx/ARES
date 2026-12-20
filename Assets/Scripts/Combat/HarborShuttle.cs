using UnityEngine;
using EpochOfWar.Player;

namespace EpochOfWar.Combat
{
    // Each leg includes the three seconds spent alongside the pier.
    public sealed class HarborShuttle : MonoBehaviour
    {
        public float west=119, east=158, deck=5;
        Rigidbody2D rider;
        HeroVitalsAndFervor hero;
        float clock;
        void Start()
        {
            hero=FindObjectOfType<HeroVitalsAndFervor>();
            rider=hero.GetComponent<Rigidbody2D>();
        }
        void FixedUpdate()
        {
            if(!hero.IsAlive)return;
            clock=Mathf.Repeat(clock+Time.fixedDeltaTime,12);
            float t=Mathf.SmoothStep(0,1,(clock%6-3)/3);
            float x=clock<6?Mathf.Lerp(west,east,t):Mathf.Lerp(east,west,t);
            float dx=x-transform.position.x;
            Vector2 p=rider.position;
            if(Mathf.Abs(p.x-transform.position.x)<5.1f && Mathf.Abs(p.y-deck)<.17f &&
                Mathf.Abs(rider.velocity.y)<.25f && hero.GetComponent<HeroMovementController>().IsGrounded)
                rider.position=p+Vector2.right*dx;
            transform.position=new Vector3(x,deck,0);
        }
    }
}

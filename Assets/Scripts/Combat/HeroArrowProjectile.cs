using System.Collections.Generic;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Combat
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class HeroArrowProjectile : MonoBehaviour
    {
        private const float Gravity = HeroArrowBallistics.Gravity;
        private const float MaxAge = 2.2f;
        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(24);
        private static Sprite fallback;
        private ContactFilter2D filter;
        private SpriteRenderer art;
        private Sprite[] frames;
        private HeroVitalsAndFervor hero;
        private WeaponData weapon;
        private Vector2 velocity;
        private float age;
        private int enemyLayer;
        private int groundLayer;

        internal static HeroArrowProjectile Create(Scene scene, SpriteRenderer shooter)
        {
            var go = new GameObject("Hero War Arrow");
            if (go.scene != scene)
                SceneManager.MoveGameObjectToScene(go, scene);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = shooter ? shooter.sortingLayerID : SortingLayer.NameToID("PlayFront");
            renderer.sortingOrder = shooter ? shooter.sortingOrder + 2 : 16;
            var projectile = go.AddComponent<HeroArrowProjectile>();
            go.SetActive(false);
            return projectile;
        }

        public void Launch(Vector3 origin, float sign, WeaponData bow, HeroVitalsAndFervor owner, Sprite[] flightFrames) =>
            LaunchWithDirection(origin, Vector2.right * sign, bow, owner, flightFrames);

        public void LaunchAimed(Vector3 origin, Vector2 direction, WeaponData bow, HeroVitalsAndFervor owner,
            Sprite[] flightFrames) => LaunchWithDirection(origin, direction.normalized, bow, owner, flightFrames);

        private void LaunchWithDirection(Vector3 origin, Vector2 direction, WeaponData bow, HeroVitalsAndFervor owner,
            Sprite[] flightFrames)
        {
            if (!art)
            {
                art = GetComponent<SpriteRenderer>();
                filter = new ContactFilter2D { useTriggers = true };
                filter.SetLayerMask(LayerMask.GetMask("Default", "Enemy", "Ground", "Hazard"));
                enemyLayer = LayerMask.NameToLayer("Enemy");
                groundLayer = LayerMask.NameToLayer("Ground");
            }

            weapon = bow;
            hero = owner;
            frames = flightFrames;
            velocity = direction * (bow.projectileSpeedPx / 16f);
            age = 0f;
            transform.position = origin;
            UpdatePose();
            gameObject.SetActive(true);
        }

        private void FixedUpdate() => StepFlight(Time.fixedDeltaTime);

        private void StepFlight(float delta)
        {
            age += delta;
            if (!hero || age > MaxAge)
            {
                gameObject.SetActive(false);
                return;
            }

            Vector2 step = velocity * delta + Vector2.down * (0.5f * Gravity * delta * delta);
            velocity.y -= Gravity * delta;
            Vector2 direction = velocity.normalized;
            int count = gameObject.scene.GetPhysicsScene2D().CircleCast(transform.position, 0.07f, step.normalized,
                step.magnitude, filter, hits);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                if (!hit.collider)
                    continue;

                IShootableTarget shootable = hit.collider.GetComponentInParent<IShootableTarget>();
                if (shootable != null && shootable.IsShootableActive &&
                    shootable.OnShotByHeroArrow(hit.point, direction, hero.gameObject))
                {
                    gameObject.SetActive(false);
                    if (hero && hero.TryGetComponent(out CombatFeedbackDirector feedback))
                        feedback.ShowTargetSpark(new Vector3(hit.point.x, hit.point.y, transform.position.z), direction);
                    return;
                }

                int layer = hit.collider.gameObject.layer;
                if (layer == enemyLayer)
                {
                    IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                    if (target == null || !target.IsAlive)
                        continue;

                    int hitstop = weapon.hitstopFrames is { Length: > 0 } ? weapon.hitstopFrames[0] : 0;
                    var payload = new DamagePayload(weapon.baseDamage, weapon.poiseBreak, direction, 1f,
                        false, weapon.fervorGainPerHit, hitstop, hero.gameObject, true);
                    DamageResult result = target.ApplyDamage(payload);
                    hero.ResolveBowImpact(new Vector3(hit.point.x, hit.point.y, transform.position.z),
                        direction, result, weapon);
                }
                else if (layer != groundLayer || hit.collider.isTrigger)
                {
                    continue;
                }

                gameObject.SetActive(false);
                return;
            }

            transform.position += (Vector3)step;
            UpdatePose();
        }

        private void UpdatePose()
        {
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
            Sprite frame = frames is { Length: > 0 } ? frames[(int)(age * 24f) % frames.Length] : null;
            art.sprite = frame ? frame : GetFallback();
        }

        private static Sprite GetFallback()
        {
            if (fallback)
                return fallback;
            const int width = 24;
            const int height = 7;
            var pixels = new Color32[width * height];
            for (int x = 1; x < width; x++)
            {
                pixels[3 * width + x] = x >= 17 ? new Color32(225, 234, 245, 255) : new Color32(183, 133, 78, 255);
                if (x >= 17 && x < 22)
                    pixels[2 * width + x] = pixels[4 * width + x] = new Color32(138, 152, 164, 255);
                if (x < 6)
                    pixels[(x % 3 + 4) * width + x] = new Color32(198, 206, 210, 255);
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            fallback = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 16f);
            fallback.hideFlags = HideFlags.HideAndDontSave;
            return fallback;
        }
    }
}

#nullable disable

using System.Collections.Generic;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    public sealed class LinebreakerShockwave : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float GroundStepUp = 4f / PixelsPerUnit;
        private const float GroundProbeDepth = 16f / PixelsPerUnit;

        private static Sprite fallbackSprite;

        private readonly Collider2D[] hits = new Collider2D[128];
        private readonly HashSet<EntityId> hitTargets = new HashSet<EntityId>(256);
        private FervorSkillData settings;
        private ContactFilter2D enemyFilter;
        private int groundMask;
        private DamagePayload payload;
        private float direction;
        private float travelUnits;
        private float strength;
        private float nextTrailAt;
        private bool moving;

        public float DistanceTravelled { get; private set; }

        public void Launch(Vector3 origin, bool facingRight, DamagePayload damage, float travelUnits, float shockwaveStrength)
        {
            var skill = GameDataLoader.LoadAll().GetFervorSkill("skill_duanzhen");
            Launch(origin, facingRight, damage, travelUnits, shockwaveStrength, skill);
        }

        internal void Launch(Vector3 origin, bool facingRight, DamagePayload damage, float travelUnits,
            float shockwaveStrength, FervorSkillData skill)
        {
            settings = skill;
            direction = facingRight ? 1f : -1f;
            this.travelUnits = Mathf.Max(0f, travelUnits);
            strength = shockwaveStrength * settings.shockwaveTrailStrengthMultiplier;
            var horizontalDirection = facingRight ? Vector2.right : Vector2.left;
            payload = new DamagePayload(damage.Amount, damage.PoiseDamage, horizontalDirection,
                damage.KnockbackImpulse, damage.GuardBreak, damage.FervorGainOnHit, damage.HitstopFrames,
                damage.Source, damage.IsPlayerAttack);
            enemyFilter = new ContactFilter2D { useTriggers = true };
            enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
            groundMask = LayerMask.GetMask("Ground", "OneWayPlatform");
            DistanceTravelled = 0f;
            nextTrailAt = settings.shockwaveTrailSpacingPx / PixelsPerUnit;
            hitTargets.Clear();
            transform.position = FollowGround(origin);

            if (!TryGetComponent(out SpriteRenderer renderer))
                renderer = gameObject.AddComponent<SpriteRenderer>();
            if (!renderer.sprite)
            {
                renderer.sprite = GetFallbackSprite();
                renderer.sortingLayerName = "PlayFront";
            }
            renderer.flipX = !facingRight;
            moving = true;
        }

        private void FixedUpdate()
        {
            if (!moving)
                return;

            float step = Mathf.Min(settings.shockwaveSpeedUnitsPerSec * Time.fixedDeltaTime,
                travelUnits - DistanceTravelled);
            Vector3 start = transform.position;
            Vector3 end = FollowGround(start + Vector3.right * (step * direction));
            Sweep(start, end);
            transform.position = end;
            DistanceTravelled += step;
            if (DistanceTravelled >= nextTrailAt && strength > 0f)
            {
                WaterShockwaveBus.EmitShockwave(end.x, strength: strength);
                nextTrailAt = DistanceTravelled + settings.shockwaveTrailSpacingPx / PixelsPerUnit;
            }

            if (DistanceTravelled >= travelUnits || step <= 0f)
            {
                moving = false;
                Destroy(gameObject);
            }
        }

        private Vector3 FollowGround(Vector3 position)
        {
            var probe = new Vector2(position.x, position.y + GroundStepUp);
            RaycastHit2D ground = Physics2D.Raycast(probe, Vector2.down, GroundProbeDepth, groundMask);
            if (ground.collider)
                position.y = ground.point.y;
            return position;
        }

        private void Sweep(Vector2 start, Vector2 end)
        {
            float height = settings.shockwaveHitHeightPx / PixelsPerUnit;
            Vector2 center = (start + end) * 0.5f + Vector2.up * (height * 0.5f);
            var size = new Vector2(Mathf.Abs(end.x - start.x) + 1f / PixelsPerUnit,
                height + Mathf.Abs(end.y - start.y));
            int count = Physics2D.OverlapBox(center, size, 0f, enemyFilter, hits);
            for (int i = 0; i < count; i++)
            {
                if (!hits[i])
                    continue;
                IDamageable target = hits[i].GetComponentInParent<IDamageable>();
                if (target is Component component && component && target.IsAlive &&
                    hitTargets.Add(component.GetEntityId()))
                    target.ApplyDamage(payload);
            }
        }

        private static Sprite GetFallbackSprite()
        {
            if (fallbackSprite)
                return fallbackSprite;

            string[] rows =
            {
                "       oo   ",
                "     ooyyo  ",
                "   ooyywwyo ",
                "  oyywwwwyoo",
                "oyywwyyyyooo",
                "oooooooooo  "
            };
            var texture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false)
            {
                name = "Linebreaker Pixels",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[texture.width * texture.height];
            for (int y = 0; y < texture.height; y++)
            {
                string row = rows[texture.height - y - 1];
                for (int x = 0; x < texture.width; x++)
                {
                    pixels[y * texture.width + x] = row[x] switch
                    {
                        'o' => new Color32(255, 95, 36, 255),
                        'y' => new Color32(255, 185, 74, 255),
                        'w' => new Color32(255, 242, 194, 255),
                        _ => default
                    };
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            fallbackSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0f), PixelsPerUnit);
            fallbackSprite.hideFlags = HideFlags.HideAndDontSave;
            return fallbackSprite;
        }
    }
}

#nullable disable

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EpochOfWar.Core
{
    public sealed class GameDataLoader
    {
        public ErasDatabase Eras { get; }
        public WeaponsDatabase Weapons { get; }
        public FervorSkillsDatabase FervorSkills { get; }
        public EnemiesDatabase Enemies { get; }
        public BossesDatabase Bosses { get; }
        public ItemsAndRelicsDatabase ItemsAndRelics { get; }
        public EventsDatabase Events { get; }
        public StagesDatabase Stages { get; }

        private GameDataLoader(Func<string, string> read)
        {
            Eras = Parse<ErasDatabase>(read("eras"));
            Weapons = Parse<WeaponsDatabase>(read("weapons"));
            FervorSkills = Parse<FervorSkillsDatabase>(read("fervor_skills"));
            Enemies = Parse<EnemiesDatabase>(read("enemies"));
            Bosses = Parse<BossesDatabase>(read("bosses"));
            ItemsAndRelics = Parse<ItemsAndRelicsDatabase>(read("items_and_relics"));
            Events = Parse<EventsDatabase>(read("events"));
            Stages = Parse<StagesDatabase>(read("stages_era1"));
        }

        public static GameDataLoader LoadAll()
        {
            return new GameDataLoader(static name =>
            {
                var asset = Resources.Load<TextAsset>("Data/" + name);
                return asset ? asset.text : null;
            });
        }

        public static GameDataLoader LoadFromDirectory(string dataDirectory)
        {
            if (string.IsNullOrWhiteSpace(dataDirectory))
                throw new ArgumentException("A data directory is required.", nameof(dataDirectory));

            return new GameDataLoader(name =>
            {
                string path = Path.Combine(dataDirectory, name + ".json");
                return File.Exists(path) ? File.ReadAllText(path) : null;
            });
        }

        public EraData GetEra(string id) => Find(Eras?.eras, id, static era => era.id);
        public WeaponData GetWeapon(string id) => Find(Weapons?.weapons, id, static weapon => weapon.id);
        public FervorSkillData GetFervorSkill(string id) => Find(FervorSkills?.skills, id, static skill => skill.id);
        public EnemyData GetEnemy(string id) => Find(Enemies?.enemies, id, static enemy => enemy.id);
        public BossData GetBoss(string id) => Find(Bosses?.bosses, id, static boss => boss.id);
        public StageData GetStage(string id) => Find(Stages?.stages, id, static stage => stage.id);

        public List<string> ValidateInvariants()
        {
            var violations = new List<string>();
            ValidateEntries(Eras?.eras, "eras", violations);
            ValidateEntries(Weapons?.weapons, "weapons", violations);
            ValidateEntries(FervorSkills?.skills, "skills", violations);
            ValidateEntries(Enemies?.enemies, "enemies", violations);
            ValidateEntries(Bosses?.bosses, "bosses", violations);
            ValidateEntries(ItemsAndRelics?.activeItems, "activeItems", violations);
            ValidateEntries(ItemsAndRelics?.passiveRelics, "passiveRelics", violations);
            ValidateEntries(Events?.events, "events", violations);
            ValidateEntries(Stages?.stages, "stages", violations);

            var campaignRules = Eras?.campaignRules;
            if (campaignRules == null)
            {
                violations.Add("Missing campaignRules.");
            }
            else
            {
                if (campaignRules.totalEras != 4)
                    violations.Add("campaignRules.totalEras must be 4.");
                if (campaignRules.allowEndlessLoop)
                    violations.Add("campaignRules.allowEndlessLoop must be false.");
                if (campaignRules.trackSpacesPerEra != 12)
                    violations.Add("campaignRules.trackSpacesPerEra must be 12.");
                if (campaignRules.warSmokeMax != 6)
                    violations.Add("campaignRules.warSmokeMax must be 6.");
            }

            if (Enemies?.enemies != null)
            {
                foreach (var enemy in Enemies.enemies)
                {
                    if (enemy != null && enemy.attackDamage != 1)
                        violations.Add($"Enemy '{enemy.id}' attackDamage must be 1.");
                }
            }

            if (Bosses?.bosses != null)
            {
                foreach (var boss in Bosses.bosses)
                {
                    if (boss == null)
                        continue;

                    if (boss.attackDamage != 1)
                        violations.Add($"Boss '{boss.id}' attackDamage must be 1.");
                    if (boss.hazardDamage != 1)
                        violations.Add($"Boss '{boss.id}' hazardDamage must be 1.");
                }
            }

            return violations;
        }

        private static T Parse<T>(string json) where T : class
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<T>(json);
        }

        private static T Find<T>(T[] entries, string id, Func<T, string> getId) where T : class
        {
            if (entries == null || string.IsNullOrEmpty(id))
                return null;

            foreach (var entry in entries)
            {
                if (entry != null && string.Equals(getId(entry), id, StringComparison.Ordinal))
                    return entry;
            }

            return null;
        }

        private static void ValidateEntries<T>(T[] entries, string name, List<string> violations) where T : class
        {
            if (entries == null || entries.Length == 0)
            {
                violations.Add($"Missing or empty {name}.");
                return;
            }

            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] == null)
                    violations.Add($"Missing {name}[{i}].");
            }
        }
    }
}

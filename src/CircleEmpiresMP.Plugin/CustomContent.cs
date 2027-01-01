using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public static class CustomContent
    {
        public const string TukanTechnicalName = "tukan_king";
        public const int TukanCanonicalRaceId = 25;
        public static int TukanRaceId { get; private set; } = TukanCanonicalRaceId;

        public const int ThingIdToucan = 205;
        public const int ThingIdRoyalToucan = 206;

        private const string PassiveTag = "-20% resource upgrade cost";
        private const string PassiveLine = "\n+20% worker speed | Exclusive flying Toucan scout | -20% resource upgrade cost";

        private static readonly int[] VanillaStandardRecruits =
        {
            2, 92, 0, 3, 178, 7, 14, 56, 9, 15, 153, 53, 19, 35, 34, 196, 201
        };

        private static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>();

        public static bool IsTukanRace(Race r)
        {
            return r != null && r.technicalName == TukanTechnicalName;
        }

        public static bool IsTukanPlayer(Player p)
        {
            return p != null && IsTukanRace(p.race);
        }

        public static bool IsToucanUnit(ThingType tt)
        {
            return tt != null && (tt.id == ThingIdToucan || tt.id == ThingIdRoyalToucan);
        }

        public static Race FindTukanRace(ManageContent mg)
        {
            if (mg == null || mg.races == null) return null;
            for (int i = 0; i < mg.races.Count; i++)
            {
                Race r = mg.races[i];
                if (IsTukanRace(r)) return r;
            }
            return null;
        }

        public static Race FindRaceByIdOrTukan(ManageContent mg, int raceId)
        {
            if (mg == null || mg.races == null) return null;
            if (raceId == TukanCanonicalRaceId || raceId == TukanRaceId)
            {
                Race tukan = FindTukanRace(mg);
                if (tukan != null) return tukan;
            }
            for (int i = 0; i < mg.races.Count; i++)
            {
                Race r = mg.races[i];
                if (r != null && r.id == raceId) return r;
            }
            if (raceId >= 0 && raceId < mg.races.Count && mg.races[raceId] != null)
            {
                return mg.races[raceId];
            }
            return null;
        }

        internal static void EnsureCustomThingTypes(DefineThingTypes def)
        {
            if (def == null) return;
            ManageContent mg = def.GetComponent<ManageContent>();
            General g = def.GetComponent<General>();
            if (mg == null || g == null || mg.thingTypes == null) return;

            List<ThingType> tt = mg.thingTypes;
            if (tt.Count > ThingIdToucan) return;

            int resCount = mg.resourceTypes != null ? mg.resourceTypes.Count : 3;
            while (tt.Count <= ThingIdRoyalToucan)
            {
                int newId = tt.Count;
                ThingType nt = new ThingType(newId);
                for (int j = 0; j < resCount; j++)
                {
                    nt.prices.Add(0);
                    nt.loots.Add(0);
                    nt.lootChances.Add(4);
                    nt.passiveIncomes.Add(0);
                }
                tt.Add(nt);
            }

            ThingType storehouse = tt[2];

            // --- Airborne Flying Scout: Toucan (205) -> Royal Toucan (206) ---
            ThingType bird = tt[ThingIdToucan];
            bird.name = "Toucan";
            bird.technicalName = "tukan_bird";
            bird.description = "Airborne scout bird. Flies freely outside circles to reveal Fog of War. Cannot attack; melee cannot reach it, towers ignore it outside circles, archers can shoot it down.";
            bird.soundSet = 0;
            bird.level = 1;
            bird.aiValue = 1;
            bird.isMobile = 1;
            bird.isBuildable = 1;
            bird.canAttack = 0;
            bird.canBeAttacked = 1;
            bird.hp = 60000;
            bird.damage = 1000; // Satisfies ValidateThingStats while canAttack == 0
            bird.speed = 58;
            bird.groundWalkingType = 2;
            bird.waterWalkingType = 2;
            bird.canCreateDeadThing = 0;
            bird.makesLevelUpSound = 1;
            if (bird.prices.Count > 1) { bird.prices[0] = 0; bird.prices[1] = 110; }
            if (bird.prices.Count > 2) { bird.prices[2] = 0; }
            bird.unlockRequirements.Add(storehouse);
            bird.periodicXpGain = 800;
            bird.xpToNextLevel = 120000;
            bird.nextLevelThingType = tt[ThingIdRoyalToucan];
            bird.uiOrder = 3.5f;

            ThingType royalBird = tt[ThingIdRoyalToucan];
            royalBird.name = "Royal Toucan";
            royalBird.technicalName = "tukan_royal_bird";
            royalBird.description = "Swift golden royal scout with wider aerial vision and higher flight speed.";
            royalBird.soundSet = 0;
            royalBird.level = 2;
            royalBird.aiValue = 2;
            royalBird.isMobile = 1;
            royalBird.isBuildable = 0;
            royalBird.canAttack = 0;
            royalBird.canBeAttacked = 1;
            royalBird.hp = 135000;
            royalBird.damage = 1000; // Satisfies ValidateThingStats while canAttack == 0
            royalBird.speed = 74;
            royalBird.groundWalkingType = 2;
            royalBird.waterWalkingType = 2;
            royalBird.canCreateDeadThing = 0;
            royalBird.xpToNextLevel = 500000;

            MpLog.Info("[CUSTOM] Registered 2 flying Toucan ThingTypes (" + ThingIdToucan + ".." + ThingIdRoyalToucan + ").");
        }

        internal static void EnsureTukanRace(ManageContent mg)
        {
            if (mg == null || mg.races == null || mg.thingTypes == null) return;
            if (FindTukanRace(mg) != null) return;
            if (mg.thingTypes.Count <= ThingIdRoyalToucan) return;

            Race tukan = new Race(mg.races.Count);
            tukan.name = "Tukan the Jungle King";
            tukan.technicalName = TukanTechnicalName;
            tukan.description = "Ruler of the emerald canopy. Commands a flying Toucan scout that soars outside circles to reveal Fog of War, harvests faster, and upgrades troops for less.";
            tukan.locked = 0;
            tukan.selectableByPlayer = 1;
            tukan.recommendedForAI = 1;
            tukan.color = new Color32(240, 170, 35, 255);

            if (tukan.startResourceBonuses.Count > 0) tukan.startResourceBonuses[0] = 300;
            if (tukan.startResourceBonuses.Count > 1) tukan.startResourceBonuses[1] = 300;
            if (tukan.startResourceBonuses.Count > 2) tukan.startResourceBonuses[2] = 150;

            tukan.killLootFactor = 1350;
            tukan.workSpeedFactor = 1200;

            tukan.AddStartThings(new ThingPack(mg.thingTypes[0], 2, 2));
            tukan.AddStartThings(new ThingPack(mg.thingTypes[ThingIdToucan], 1, 1));
            tukan.AddNewCircleThings(new ThingPack(mg.thingTypes[2], 1, 1));
            tukan.AddNewCircleThings(new ThingPack(mg.thingTypes[4], 1, 1));

            tukan.reqruitList.Clear();
            for (int i = 0; i < VanillaStandardRecruits.Length; i++)
            {
                int id = VanillaStandardRecruits[i];
                if (id >= 0 && id < mg.thingTypes.Count && mg.thingTypes[id] != null)
                {
                    tukan.AddReqruitlist(mg.thingTypes[id]);
                }
            }
            tukan.AddReqruitlist(mg.thingTypes[ThingIdToucan]);

            mg.races.Add(tukan);
            TukanRaceId = tukan.id;
            MpLog.Info("[CUSTOM] Added Tukan the Jungle King race (initial id=" + tukan.id + ").");
        }

        internal static void SyncTukanRaceIndex(ManageContent mg)
        {
            if (mg == null || mg.races == null) return;
            for (int i = 0; i < mg.races.Count; i++)
            {
                Race r = mg.races[i];
                if (IsTukanRace(r))
                {
                    r.id = i;
                    r.locked = 0;
                    TukanRaceId = i;
                    MpLog.Info("[CUSTOM] Synced Tukan race index after DLC filter: id=" + TukanRaceId);
                    break;
                }
            }
        }

        internal static void AppendTukanPassiveText(ManageContent mg)
        {
            Race tukan = FindTukanRace(mg);
            if (tukan == null) return;
            if (tukan.perkDescription == null) tukan.perkDescription = string.Empty;
            if (tukan.perkDescription.IndexOf(PassiveTag, StringComparison.OrdinalIgnoreCase) < 0)
            {
                tukan.perkDescription += PassiveLine;
            }
        }

        internal static void EnsureLocalizationKeys(LocalizationManager lm)
        {
            if (lm == null || lm.dictionary == null) return;
            Dictionary<string, string> d = lm.dictionary;

            SetIfMissing(d, "leaders_" + TukanTechnicalName + "_name", "Tukan the Jungle King");
            SetIfMissing(d, "leaders_" + TukanTechnicalName + "_description", "Ruler of the emerald canopy. Commands a flying Toucan scout that soars outside circles to reveal Fog of War, harvests faster, and upgrades troops for less.");

            SetThingLocIfMissing(d, "tukan_bird", "Toucan", "Airborne scout bird. Flies freely outside circles to reveal Fog of War. Cannot attack; melee cannot reach it, towers ignore it outside circles, archers can shoot it down.");
            SetThingLocIfMissing(d, "tukan_royal_bird", "Royal Toucan", "Swift golden royal scout with wider aerial vision and higher flight speed.");
        }

        private static void SetThingLocIfMissing(Dictionary<string, string> d, string tech, string name, string desc)
        {
            SetIfMissing(d, "things_" + tech + "_name", name);
            SetIfMissing(d, "things_" + tech + "_description", desc);
        }

        private static void SetIfMissing(Dictionary<string, string> d, string key, string value)
        {
            if (!d.ContainsKey(key)) d[key] = value;
        }

        internal static void LoadAndAssignSprites(ManageContent mg)
        {
            if (mg == null) return;
            try
            {
                Texture2D leaderTex = LoadEmbeddedTexture("tukan_leader.png");
                Race tukan = FindTukanRace(mg);
                if (tukan != null && leaderTex != null)
                {
                    tukan.sprite = CreateSpriteCached("tukan_leader", leaderTex, 100f, new Vector2(0.5f, 0.5f));
                }

                Texture2D[] flyFrames =
                {
                    LoadEmbeddedTexture("tukan_bird_fly0.png"),
                    LoadEmbeddedTexture("tukan_bird_fly1.png"),
                    LoadEmbeddedTexture("tukan_bird_fly2.png"),
                    LoadEmbeddedTexture("tukan_bird_fly3.png")
                };

                Vector2 birdPivot = new Vector2(0.5f, 0.5f);
                AssignFlyingBirdSprites(mg, ThingIdToucan, "tukan_bird_l1", flyFrames, 155f, birdPivot, 0, 0, 0);
                AssignFlyingBirdSprites(mg, ThingIdRoyalToucan, "tukan_bird_l2", flyFrames, 135f, birdPivot, 24, 18, -8);

                int okCount = 0;
                if (IsBirdAnimReady(mg, ThingIdToucan)) okCount++;
                if (IsBirdAnimReady(mg, ThingIdRoyalToucan)) okCount++;
                MpLog.Info("[CUSTOM] Loaded Tukan leader (id=" + TukanRaceId + ", sprite=" + (tukan != null && tukan.sprite != null) + ") and " + okCount + "/2 flying Toucan bird types (205..206, fly=4f).");
            }
            catch (Exception ex)
            {
                MpLog.Error("[CUSTOM] LoadAndAssignSprites failed: " + ex);
            }
        }

        private static bool IsBirdAnimReady(ManageContent mg, int thingId)
        {
            if (mg.thingTypes == null || thingId < 0 || thingId >= mg.thingTypes.Count) return false;
            ThingType tt = mg.thingTypes[thingId];
            return tt != null
                && tt.sprite != null
                && tt.spriteWater != null
                && tt.spriteSizeFixedForUI != null
                && tt.spritesMoving != null && tt.spritesMoving.Count == 4
                && tt.spritesMovingWater != null && tt.spritesMovingWater.Count == 4;
        }

        private static void AssignFlyingBirdSprites(
            ManageContent mg,
            int thingId,
            string keyPrefix,
            Texture2D[] flyFrames,
            float ppu,
            Vector2 pivot,
            int addR,
            int addG,
            int addB)
        {
            if (mg.thingTypes == null || thingId < 0 || thingId >= mg.thingTypes.Count) return;
            ThingType tt = mg.thingTypes[thingId];
            if (tt == null || flyFrames == null || flyFrames.Length < 4) return;

            bool needsTint = (addR != 0 || addG != 0 || addB != 0);
            Texture2D[] texs = new Texture2D[4];
            Sprite[] sps = new Sprite[4];
            for (int i = 0; i < 4; i++)
            {
                Texture2D src = flyFrames[i];
                if (src == null) continue;
                string key = keyPrefix + "_fly" + i;
                texs[i] = needsTint ? CreateTintedTexture(key, src, addR, addG, addB) : src;
                sps[i] = CreateSpriteCached(key, texs[i], ppu, pivot);
            }

            if (sps[1] != null)
            {
                tt.pivot = pivot;
                tt.sprite = sps[1];
                tt.spriteWater = sps[1]; // Airborne birds fly OVER water without submerging!
                tt.spriteSizeFixedForUI = CreateSpriteCached(keyPrefix + "_ui", texs[1], ppu, new Vector2(0.5f, 0.5f));
            }

            if (sps[0] != null && sps[1] != null && sps[2] != null && sps[3] != null)
            {
                tt.spritesMoving = new List<Sprite> { sps[0], sps[1], sps[2], sps[3] };
                tt.spritesMovingWater = new List<Sprite> { sps[0], sps[1], sps[2], sps[3] };
                tt.SetMovingAnimationFrameDurations(95);
            }
        }

        private static Sprite CreateSpriteCached(string key, Texture2D tex, float ppu, Vector2 pivot)
        {
            Sprite existing;
            if (_spriteCache.TryGetValue(key, out existing) && existing != null) return existing;
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, ppu);
            sp.name = key;
            _spriteCache[key] = sp;
            return sp;
        }

        private static Texture2D LoadEmbeddedTexture(string fileSuffix)
        {
            Texture2D cached;
            if (_textureCache.TryGetValue(fileSuffix, out cached) && cached != null) return cached;

            Assembly asm = Assembly.GetExecutingAssembly();
            string match = null;
            string[] names = asm.GetManifestResourceNames();
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i].EndsWith(fileSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    match = names[i];
                    break;
                }
            }
            if (match == null)
            {
                MpLog.Warn("[CUSTOM] Missing embedded sprite resource: " + fileSuffix);
                return null;
            }

            byte[] bytes;
            using (Stream s = asm.GetManifestResourceStream(match))
            {
                if (s == null) return null;
                bytes = new byte[s.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = s.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool ok = ImageConversion.LoadImage(tex, bytes);
            if (!ok)
            {
                MpLog.Warn("[CUSTOM] ImageConversion.LoadImage failed for " + match);
                return null;
            }
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = fileSuffix;
            _textureCache[fileSuffix] = tex;
            return tex;
        }

        private static Texture2D CreateTintedTexture(string key, Texture2D src, int addR, int addG, int addB)
        {
            if (src == null) return null;
            Texture2D cached;
            if (_textureCache.TryGetValue(key, out cached) && cached != null) return cached;

            try
            {
                Color32[] pixels = src.GetPixels32();
                Color32[] tinted = new Color32[pixels.Length];
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 c = pixels[i];
                    // Preserve transparency and dark ink outlines
                    if (c.a > 20 && (c.r + c.g + c.b) > 130)
                    {
                        int r = c.r + addR;
                        int g = c.g + addG;
                        int b = c.b + addB;
                        tinted[i] = new Color32(
                            (byte)(r < 0 ? 0 : (r > 255 ? 255 : r)),
                            (byte)(g < 0 ? 0 : (g > 255 ? 255 : g)),
                            (byte)(b < 0 ? 0 : (b > 255 ? 255 : b)),
                            c.a);
                    }
                    else
                    {
                        tinted[i] = c;
                    }
                }
                Texture2D dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
                dst.SetPixels32(tinted);
                dst.Apply(false, false);
                dst.filterMode = FilterMode.Bilinear;
                dst.wrapMode = TextureWrapMode.Clamp;
                dst.name = key;
                _textureCache[key] = dst;
                return dst;
            }
            catch (Exception ex)
            {
                MpLog.Warn("[CUSTOM] CreateTintedTexture fallback for " + key + ": " + ex.Message);
                return src;
            }
        }
    }

    [HarmonyPatch(typeof(DefineThingTypes), "Define")]
    internal static class DefineThingTypesDefinePatch
    {
        private static void Postfix(DefineThingTypes __instance)
        {
            CustomContent.EnsureCustomThingTypes(__instance);
        }
    }

    [HarmonyPatch(typeof(ManageContent), "CreateRaces")]
    internal static class ManageContentCreateRacesPatch
    {
        private static void Postfix(ManageContent __instance)
        {
            CustomContent.EnsureTukanRace(__instance);
        }
    }

    [HarmonyPatch(typeof(ManageContent), "RemoveRaceOptionsWithDLCsInstalled")]
    internal static class ManageContentRemoveRaceOptionsPatch
    {
        private static void Postfix(ManageContent __instance)
        {
            CustomContent.SyncTukanRaceIndex(__instance);
        }
    }

    [HarmonyPatch(typeof(ManageContent), "UpdateRaceTexts")]
    internal static class ManageContentUpdateRaceTextsPatch
    {
        private static void Postfix(ManageContent __instance)
        {
            CustomContent.AppendTukanPassiveText(__instance);
        }
    }

    [HarmonyPatch(typeof(LocalizationManager), "ApplyCurrentLocalization")]
    internal static class LocalizationManagerApplyPatch
    {
        private static void Prefix(LocalizationManager __instance)
        {
            CustomContent.EnsureLocalizationKeys(__instance);
        }
    }

    [HarmonyPatch(typeof(General), "LoadUnlockedStatuses")]
    internal static class GeneralLoadUnlockedStatusesPatch
    {
        private static void Postfix(General __instance)
        {
            if (__instance == null || __instance.manageContent == null) return;
            Race tukan = CustomContent.FindTukanRace(__instance.manageContent);
            if (tukan != null) tukan.locked = 0;
        }
    }

    [HarmonyPatch(typeof(ManageContent), "ImportIconAndMiscImages")]
    internal static class ManageContentImportIconAndMiscImagesPatch
    {
        private static void Postfix(ManageContent __instance)
        {
            CustomContent.LoadAndAssignSprites(__instance);
        }
    }

    [HarmonyPatch(typeof(Thing), "GainXp")]
    internal static class ThingGainXpTukanPassivePatch
    {
        private static void Prefix(Thing __instance, ref int amount)
        {
            if (__instance == null || amount <= 0) return;
            int remaining = __instance.xpMax - __instance.xp;
            if (remaining > 0 && amount >= remaining) return;
            if (CustomContent.IsTukanPlayer(__instance.player) && CustomContent.IsToucanUnit(__instance.thingType))
            {
                amount = Mathf.RoundToInt(amount * 1.25f);
            }
        }
    }
}

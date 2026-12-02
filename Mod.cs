using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Events;
using KMod;

namespace NewLightsOut
{
    public static class Config
    {
        public static bool Enabled = true;
        public static float DarknessBase = 0.6f;
        public static float EquipLightBonus = 6.0f;
        public static int PresetIndex = 3;

        public static readonly string[] PresetNames = { "Выкл", "Ярко", "Тускло", "Сумерки", "Темно", "Мрак" };
        public static readonly float[]  PresetValues = { 0.0f,   0.2f,    0.4f,     0.6f,      0.8f,     1.0f };
    }

    public static class ToggleController
    {
        public static void NextPreset()
        {
            Config.PresetIndex = (Config.PresetIndex + 1) % Config.PresetNames.Length;
            Config.Enabled = (Config.PresetIndex > 0);
            Config.DarknessBase = Config.Enabled ? Config.PresetValues[Config.PresetIndex] : 0f;
            Debug.Log("[NewLightsOut] Уровень: " + Config.PresetNames[Config.PresetIndex]);
            SaveConfig();
        }
        
        private static void SaveConfig()
        {
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Config.json");
                if (File.Exists(path))
                {
                    string raw = File.ReadAllText(path);
                    raw = Regex.Replace(raw, "\"Enabled\":\\s*(true|false)", "\"Enabled\": " + Config.Enabled.ToString().ToLower());
                    raw = Regex.Replace(raw, "\"DarknessBase\":\\s*[0-9.]+", "\"DarknessBase\": " + Config.DarknessBase.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                    raw = Regex.Replace(raw, "\"EquipLightBonus\":\\s*[0-9.]+", "\"EquipLightBonus\": " + Config.EquipLightBonus.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                    raw = Regex.Replace(raw, "\"PresetIndex\":\\s*[0-9]+", "\"PresetIndex\": " + Config.PresetIndex);
                    File.WriteAllText(path, raw);
                }
            }
            catch { /* Игнорируем */ }
        }
    }

    public class Mod : UserMod2
    {
        public static Harmony HarmonyInstance;

        public override void OnLoad(Harmony harmony)
        {
            HarmonyInstance = harmony;
            try
            {
                Debug.Log("[NewLightsOut] Загрузка...");
                LoadConfig();

                SafePatch(harmony, typeof(PropertyTextures), "UpdateProperty", typeof(FogPatch));
                SafePatch(harmony, typeof(PauseScreen), "ConfigureButtonInfos", typeof(PauseButtonPatch));
                SafePatch(harmony, typeof(Game), "OnSpawn", typeof(GameOnSpawnPatch));
                    
                Debug.Log("[NewLightsOut] Патчи применены (U60).");
            }
            catch (Exception e) { Debug.LogError("[NewLightsOut] КРИТИЧЕСКАЯ ОШИБКА: " + e); }
            
            base.OnLoad(harmony);
        }

        private void SafePatch(Harmony harmony, Type targetType, string methodName, Type patchType)
        {
            try
            {
                MethodInfo original = targetType.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
                if (original == null) { Debug.LogWarning("[NewLightsOut] Метод " + targetType.Name + "." + methodName + " не найден"); return; }
                MethodInfo prefix = patchType.GetMethod("Prefix", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                MethodInfo postfix = patchType.GetMethod("Postfix", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                harmony.Patch(original, prefix != null ? new HarmonyMethod(prefix) : null, postfix != null ? new HarmonyMethod(postfix) : null);
            }
            catch (Exception e) { Debug.LogWarning("[NewLightsOut] Ошибка патча " + methodName + ": " + e.Message); }
        }

        private static void LoadConfig()
        {
            string path = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Config.json");
            if (!File.Exists(path)) { File.WriteAllText(path, "{ \"Enabled\": true, \"DarknessBase\": 0.6, \"EquipLightBonus\": 6.0, \"PresetIndex\": 3 }"); return; }
            try
            {
                string raw = File.ReadAllText(path), text = raw.Replace(" ", "").Replace("\r", "").Replace("\n", "").Replace("\t", "");
                Config.Enabled = text.Contains("\"Enabled\":true");
                Config.DarknessBase = ParseValue(text, "DarknessBase", 0.6f);
                Config.EquipLightBonus = ParseValue(text, "EquipLightBonus", 6.0f);
                Config.PresetIndex = ParseInt(text, "PresetIndex", 3);
                
                if (Config.PresetIndex < 0 || Config.PresetIndex >= Config.PresetNames.Length) Config.PresetIndex = 3;
                Config.Enabled = (Config.PresetIndex > 0);
                Config.DarknessBase = Config.Enabled ? Config.PresetValues[Config.PresetIndex] : 0f;
                
                Debug.Log("[NewLightsOut] КОНФИГ: Режим=" + Config.PresetNames[Config.PresetIndex] + " | Свет=+" + Config.EquipLightBonus);
            }
            catch (Exception e) { Debug.LogError("[NewLightsOut] Ошибка конфига: " + e.Message); }
        }

        private static float ParseValue(string s, string key, float def) 
        { int i = s.IndexOf("\"" + key + "\":"); if (i < 0) return def; int c = s.IndexOf(':', i), n = s.IndexOfAny("0123456789-.".ToCharArray(), c), e = s.IndexOfAny(",}\r\n".ToCharArray(), n + 1); if (e < 0) e = s.Length; float v; return float.TryParse(s.Substring(n, e - n).Replace(',', '.'), out v) ? v : def; }
        private static int ParseInt(string s, string key, int def) 
        { int i = s.IndexOf("\"" + key + "\":"); if (i < 0) return def; int c = s.IndexOf(':', i), n = s.IndexOfAny("0123456789-".ToCharArray(), c), e = s.IndexOfAny(",}\r\n".ToCharArray(), n + 1); if (e < 0) e = s.Length; int v; return int.TryParse(s.Substring(n, e - n), out v) ? v : def; }
    }

    public static class FogPatch
    {
        private static readonly int[] DX = { -1, 0, 1, 1, 1, 0, -1, -1 };
        private static readonly int[] DY = { -1, -1, -1, 0, 1, 1, 1, 0 };

        private static FieldInfo buffersField;
        private static FieldInfo simPropertyField;
        private static MethodInfo lockMethod;
        private static MethodInfo unlockMethod;
        private static bool initialized = false;
        private static bool loggedError = false;

        private static void InitReflection()
        {
            if (initialized) return;
            initialized = true;

            buffersField = typeof(PropertyTextures).GetField("textureBuffers", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Type texPropType = typeof(PropertyTextures).GetNestedType("TextureProperties", BindingFlags.Public | BindingFlags.NonPublic);
            if (texPropType != null)
                simPropertyField = texPropType.GetField("simProperty", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            if (buffersField != null)
            {
                Type tbType = buffersField.FieldType.GetElementType();
                lockMethod = tbType.GetMethod("Lock", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                unlockMethod = tbType.GetMethod("Unlock", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            }
        }

        public static bool Prefix(PropertyTextures __instance, object p, int x0, int y0, int x1, int y1)
        {
            if (!Config.Enabled) return true;

            try
            {
                InitReflection();
                if (buffersField == null || simPropertyField == null || lockMethod == null || unlockMethod == null)
                    return true;

                int propIndex = (int)simPropertyField.GetValue(p);
                if (propIndex != (int)PropertyTextures.Property.FogOfWar)
                    return true;

                Array buffers = buffersField.GetValue(__instance) as Array;
                if (buffers == null || propIndex >= buffers.Length)
                    return true;

                object fogBuffer = buffers.GetValue(propIndex);
                if (fogBuffer == null)
                    return true;

                int width = x1 - x0 + 1;
                int height = y1 - y0 + 1;
                TextureRegion region = (TextureRegion)lockMethod.Invoke(fogBuffer, new object[] { x0, y0, width, height });

                try
                {
                    byte[] visible = Grid.Visible;
                    float threshold = 1800f, db = Config.DarknessBase, lowest = 200f * (1f - db);
                    if (lowest < 0f) lowest = 0f;

                    for (int y = y0; y <= y1; y++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            int cell = Grid.XYToCell(x, y);
                            if (visible[cell] == 0) { region.SetBytes(x, y, 0); continue; }
                            int lux = Grid.LightIntensity[cell];
                            if (lux == 0) { int sum = 0, count = 0; for (int i = 0; i < 8; i++) { int nx = x + DX[i], ny = y + DY[i], nCell = Grid.XYToCell(nx, ny); if (Grid.IsValidCell(nCell)) { sum += Grid.LightIntensity[nCell]; count++; } } lux = count > 0 ? sum / count : 0; }
                            float factor = Mathf.Clamp01(lux / threshold);
                            byte fog = (byte)Mathf.Lerp(lowest, 255f, factor);
                            region.SetBytes(x, y, fog);
                        }
                    }
                }
                finally
                {
                    unlockMethod.Invoke(fogBuffer, new object[] { region });
                }

                return false;
            }
            catch (Exception e)
            {
                if (!loggedError) { Debug.LogWarning("[NewLightsOut] FogPatch ошибка: " + e); loggedError = true; }
                return true;
            }
        }
    }

    public static class PauseButtonPatch
    {
        private static PauseScreen currentScreen;
        private static readonly KButtonMenu.ButtonInfo LightsOutButton = 
            new KButtonMenu.ButtonInfo("[LightsOut] Загрузка...", Action.NumActions, new UnityAction(OnLightsOutPressed));

        public static void Postfix(PauseScreen __instance, ref IList<KButtonMenu.ButtonInfo> ___buttons)
        {
            currentScreen = __instance;
            try
            {
                var list = new List<KButtonMenu.ButtonInfo>(___buttons);
                LightsOutButton.isEnabled = true;
                var field = typeof(KButtonMenu.ButtonInfo).GetField("text", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null) field.SetValue(LightsOutButton, "[LightsOut] " + Config.PresetNames[Config.PresetIndex]);
                
                int insertIndex = 5;
                for (int i = 0; i < list.Count; i++) { if (list[i].text != null && list[i].text.Contains("OPTIONS")) { insertIndex = i + 1; break; } }
                list.Insert(insertIndex, LightsOutButton);
                ___buttons = list;
            }
            catch (Exception e) { Debug.LogError("[NewLightsOut] Ошибка кнопки: " + e); }
        }

        private static void OnLightsOutPressed()
        {
            ToggleController.NextPreset();
            string newText = "[LightsOut] " + Config.PresetNames[Config.PresetIndex];
            var field = typeof(KButtonMenu.ButtonInfo).GetField("text", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null) field.SetValue(LightsOutButton, newText);

            if (currentScreen != null)
            {
                var texts = currentScreen.GetComponentsInChildren<LocText>(true);
                if (texts != null)
                {
                    foreach (var lt in texts)
                    {
                        if (lt != null && lt.text != null && lt.text.StartsWith("[LightsOut]"))
                        {
                            lt.text = newText;
                            break;
                        }
                    }
                }
            }
        }
    }

    public static class GameOnSpawnPatch
    {
        public static void Postfix()
        {
            var dupes = UnityEngine.Object.FindObjectsOfType(typeof(MinionIdentity));
            if (dupes == null) return;
            foreach (var o in dupes)
            {
                var dupe = o as MinionIdentity;
                if (dupe != null && dupe.gameObject.GetComponent<HatLight>() == null)
                    dupe.gameObject.AddComponent<HatLight>();
            }
        }
    }

    public class HatLight : MonoBehaviour
    {
        private Light2D light2D;
        private MinionResume resume;
        private ChoreDriver choreDriver;
        private float timer = 0.3f;
        private bool isLit = false;

        void Start()
        {
            resume = GetComponent<MinionResume>();
            if (resume == null) resume = GetComponentInChildren<MinionResume>(true);
            if (resume == null) resume = GetComponentInParent<MinionResume>(true);
            if (resume == null) { Destroy(this); return; }

            choreDriver = GetComponent<ChoreDriver>();

            light2D = gameObject.AddComponent<Light2D>();
            light2D.Color = new Color(1f, 0.92f, 0.75f, 1f);
            light2D.Offset = new Vector2(0f, 0.5f);
            light2D.Range = 6f;
            light2D.Lux = 450;
            light2D.shape = LightShape.Circle;
            light2D.enabled = false;
        }

        void Update()
        {
            if (resume == null) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.3f;

            string hat = resume.CurrentHat;
            var chore = choreDriver != null ? choreDriver.GetCurrentChore() : null;

            int cell = Grid.PosToCell(transform.position);
            bool onBed = false;
            if (Grid.IsValidCell(cell))
            {
                GameObject bld = Grid.Objects[cell, (int)ObjectLayer.Building];
                onBed = bld != null && bld.GetComponent<Bed>() != null;
            }
            
            bool hasLight = !string.IsNullOrEmpty(hat) && !(onBed && chore != null && chore.GetType().Name == "SleepChore");

            if (hasLight != isLit)
            {
                isLit = hasLight;
                if (light2D != null) light2D.enabled = isLit;
            }
        }
    }
}

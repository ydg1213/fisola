using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace fisola.Content.Locale
{
    // 모드에서 쓰는 언어 (순서 = Strings.tsv의 열 순서, 저장 파일에도 이 이름이 들어감)
    public enum ModLanguage { Korean, English, Chinese, Japanese, Russian, Atlantean }

    // ================================================================
    //  모드 전용 언어 시스템
    //   - 모든 글자는 Content/Lang/Strings.tsv 표에 있습니다. (열: key, ko, en, zh, ja, ru, at)
    //     표만 고치면 번역이 바뀌고, 칸이 비어 있으면 영어 → 한국어 순서로 대신 씁니다.
    //   - 코드에서는 L.T("키") 또는 L.F("키", 값...) 로 꺼내 씁니다. ({0},{1} 자리에 값이 들어감)
    //   - 고른 언어는 게임 저장 폴더의 fisola_language.txt 에 기억됩니다. (플레이어마다가 아니라 컴퓨터마다)
    // ================================================================
    public static class L
    {
        public const int Count = 6;
        const string TablePath = "Content/Lang/Strings.tsv";
        const string SaveFileName = "fisola_language.txt";

        // 언어 선택 화면에 크게 적히는 이름 (번역하지 않음)
        public static readonly string[] NativeNames = { "한국어", "English", "简体中文", "日本語", "Русский", "Glubblantis" };

        public static ModLanguage Current { get; private set; } = ModLanguage.Korean;

        static Dictionary<string, string[]> table = new Dictionary<string, string[]>();

        internal static void Load(Mod mod)
        {
            table = new Dictionary<string, string[]>();
            try
            {
                if (mod.FileExists(TablePath))
                    Parse(Encoding.UTF8.GetString(mod.GetFileBytes(TablePath)));
                else
                    mod.Logger.Warn("언어 표를 찾을 수 없습니다: " + TablePath);
            }
            catch (Exception e)
            {
                mod.Logger.Warn("언어 표를 읽지 못했습니다: " + e.Message);
            }

            Current = LoadSaved() ?? DefaultLanguage();
        }

        internal static void Unload() => table = new Dictionary<string, string[]>();

        static void Parse(string text)
        {
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#' || line.StartsWith("key\t"))
                    continue;
                string[] cols = line.Split('\t');
                var row = new string[Count];
                for (int i = 0; i < Count; i++)
                    row[i] = i + 1 < cols.Length ? cols[i + 1].Replace("\\n", "\n") : "";
                table[cols[0]] = row;
            }
        }

        // 처음 실행할 때 고르는 언어: 게임이 중국어/러시아어면 그 언어, 한글 패치가 있으면 한국어, 아니면 영어
        static ModLanguage DefaultLanguage()
        {
            string culture = Language.ActiveCulture?.Name ?? "";
            if (culture.StartsWith("zh")) return ModLanguage.Chinese;
            if (culture.StartsWith("ru")) return ModLanguage.Russian;
            if (ModLoader.HasMod("tmodkor1449")) return ModLanguage.Korean;
            return ModLanguage.English;
        }

        static string SavePath => Path.Combine(Main.SavePath, SaveFileName);

        static ModLanguage? LoadSaved()
        {
            try
            {
                if (File.Exists(SavePath) && Enum.TryParse(File.ReadAllText(SavePath).Trim(), out ModLanguage saved))
                    return saved;
            }
            catch (Exception) { }
            return null;
        }

        public static void Set(ModLanguage lang)
        {
            Current = lang;
            try { File.WriteAllText(SavePath, lang.ToString()); }
            catch (Exception) { }
        }

        public static bool Has(string key) => table.ContainsKey(key);

        // 지정한 언어의 글자 (빈 칸이면 영어 → 한국어 → 키 이름 순서로 대신 씀)
        public static string In(ModLanguage lang, string key)
        {
            if (!table.TryGetValue(key, out string[] row))
                return key;
            string s = row[(int)lang];
            if (s.Length == 0) s = row[(int)ModLanguage.English];
            if (s.Length == 0) s = row[(int)ModLanguage.Korean];
            return s.Length == 0 ? key : s;
        }

        public static string T(string key) => In(Current, key);

        public static string F(string key, params object[] args) => Format(T(key), args);

        // 게임 기본 글꼴로만 그려지는 곳(버프 설명 등)에 씀: 그 글꼴에 없는 글자가 있으면 영어로 보여 줌
        public static string Safe(string key, params object[] args)
        {
            string s = F(key, args);
            return FText.VanillaCanDraw(s) ? s : Format(In(ModLanguage.English, key), args);
        }

        static string Format(string pattern, object[] args)
        {
            if (args == null || args.Length == 0)
                return pattern;
            try { return string.Format(CultureInfo.InvariantCulture, pattern, args); }
            catch (FormatException) { return pattern; }
        }

        public static string Join(IEnumerable<string> items) => string.Join(", ", items);
    }

    public class LanguageSystem : ModSystem
    {
        public override void Load()
        {
            L.Load(Mod);
            if (!Main.dedServ)
                FText.Load(Mod);
        }

        public override void Unload()
        {
            L.Unload();
            FText.Unload();
        }
    }
}

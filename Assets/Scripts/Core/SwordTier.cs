namespace Smithy.Core
{
    /// <summary>강화 단계에 따라 검이 다른 검으로 바뀐다.</summary>
    public sealed class SwordTier
    {
        public readonly int MinLevel;
        public readonly string Name;

        public SwordTier(int minLevel, string name)
        {
            MinLevel = minLevel;
            Name = name;
        }
    }

    public static class SwordTiers
    {
        public static readonly SwordTier[] All =
        {
            new SwordTier(0, "녹슨 쇠검"),
            new SwordTier(8, "무쇠 장검"),
            new SwordTier(16, "강철 기사검"),
            new SwordTier(26, "서리날 검"),
            new SwordTier(38, "화염 대검"),
            new SwordTier(50, "그림자 검"),
            new SwordTier(64, "황금 성검"),
            new SwordTier(80, "별빛 검"),
        };

        public static int IndexFor(int level)
        {
            int index = 0;
            for (int i = 0; i < All.Length; i++)
                if (level >= All[i].MinLevel) index = i;
            return index;
        }

        public static SwordTier For(int level) => All[IndexFor(level)];
    }
}

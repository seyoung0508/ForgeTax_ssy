using TMPro;

namespace Smithy
{
    /// <summary>
    /// 한글 TMP 폰트 공용 보관소. ForgeHud의 font 필드에 넣은 폰트를 3D 텍스트(자판기, 유물 카드)도 함께 쓴다.
    /// TMP 기본 폰트(LiberationSans)에는 한글이 없어서 네모로 나온다 — 반드시 한글 폰트 에셋을 연결할 것.
    /// </summary>
    public static class UIFont
    {
        static TMP_FontAsset _font;

        public static TMP_FontAsset Font
        {
            get => _font != null ? _font : TMP_Settings.defaultFontAsset;
            set => _font = value;
        }

        public static void ApplyTo(TMP_Text text)
        {
            TMP_FontAsset f = Font;
            if (text != null && f != null) text.font = f;
        }
    }
}

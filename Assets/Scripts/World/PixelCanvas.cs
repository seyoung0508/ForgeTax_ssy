using System.Collections.Generic;
using UnityEngine;

namespace Smithy.World
{
    /// <summary>
    /// 코드로 픽셀아트를 그리기 위한 작은 캔버스. (0,0)이 왼쪽 아래.
    /// 나중에 실제 그림 파일로 교체하기 전까지 임시 그래픽을 만드는 용도.
    /// </summary>
    public sealed class PixelCanvas
    {
        public const float PixelsPerUnit = 16f;

        public readonly int Width;
        public readonly int Height;
        readonly Color32[] _px;

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _px = new Color32[width * height];
        }

        public void Set(int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            _px[y * Width + x] = c;
        }

        public Color32 Get(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return new Color32(0, 0, 0, 0);
            return _px[y * Width + x];
        }

        public void Rect(int x, int y, int w, int h, Color32 c)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++)
                    Set(i, j, c);
        }

        /// <summary>문자 지도로 그린다. rows[0]이 맨 윗줄. palette에 없는 문자는 투명.</summary>
        public void Map(int ox, int oy, string[] rows, Dictionary<char, Color32> palette)
        {
            for (int r = 0; r < rows.Length; r++)
            {
                int y = oy + rows.Length - 1 - r;
                string row = rows[r];
                for (int x = 0; x < row.Length; x++)
                {
                    Color32 c;
                    if (palette.TryGetValue(row[x], out c)) Set(ox + x, y, c);
                }
            }
        }

        /// <summary>불투명 픽셀 둘레의 투명 픽셀을 테두리 색으로 칠한다.</summary>
        public void Outline(Color32 c)
        {
            var mark = new List<int>();
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    if (Get(x, y).a != 0) continue;
                    if (Get(x - 1, y).a > 0 || Get(x + 1, y).a > 0 || Get(x, y - 1).a > 0 || Get(x, y + 1).a > 0)
                        mark.Add(y * Width + x);
                }
            }
            foreach (int i in mark) _px[i] = c;
        }

        public Sprite ToSprite(string name, Vector2 pivot, FilterMode filter = FilterMode.Point)
        {
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            tex.filterMode = filter;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(_px);
            tex.Apply();
            tex.name = name;
            Sprite s = Sprite.Create(tex, new Rect(0, 0, Width, Height), pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = name;
            return s;
        }

        /// <summary>좌표로 정해지는 0~1 의사 난수 (같은 좌표면 항상 같은 값).</summary>
        public static float Hash(int x, int y, int seed = 0)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }

        public static Color32 Shade(Color32 c, float k)
        {
            return new Color32(
                (byte)Mathf.Clamp(c.r * k, 0, 255),
                (byte)Mathf.Clamp(c.g * k, 0, 255),
                (byte)Mathf.Clamp(c.b * k, 0, 255),
                c.a);
        }
    }
}

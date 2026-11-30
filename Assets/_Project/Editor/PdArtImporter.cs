using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PD.Core;
using UnityEditor;
using UnityEngine;

namespace PD.EditorTools
{
    /// <summary>
    /// 에디터 메뉴 <c>PD/Import Design Art</c>: 설계도 폴더(현의 <c>Pachinko Dungeon</c>)에서 HTML 빌드가 쓰는 그림을 가져와 <c>Assets/_Project/Art/</c>에 둔다 (임시, U4-b).
    /// 클라우드의 구현 세션은 LFS에 그림을 올리지 못해서(github-cloud.s3.amazonaws.com이 막혀 있다) 현의 유니티에서 이 메뉴가 만든다. 만든 PNG는 LFS로 커밋한다.
    /// <list type="bullet">
    /// <item>캐릭터 대기 그림 → <c>Art/Characters/{ID}.png</c>: HTML 빌드의 <c>Build/js/art/cast_img.js</c>가 쓰는 원본
    /// <c>Art/Character/source/codex16/{ID}.png</c>(Codex 4 × 4칸)의 1칸(대기 첫 칸)을 잘라 투명한 가장자리를 떼고,
    /// 높이를 cast_img.js의 설계 키(fh × k, HTML HEIGHT 330 단위)에 맞춘다. 그래서 그림의 픽셀 높이가 설계 단위의 키다 (화면이 L.key / 330을 곱한다).</item>
    /// <item>핀볼 사제 배경 45컷 → <c>Art/UI/PinballBg/frame_001.png</c> ~ (U4-c, 인트로·로딩의 배경): HTML 빌드의 <c>Build/sprites/pinball/frame_*.webp</c>(496 × 640)는
    /// UI의 <c>Art/UI/핀볼_사제_45컷_좌우확장/webp/</c>와 같은 파일이고, 유니티는 WebP를 읽지 못해서 그 원본 <c>Art/UI/핀볼_사제_45컷_좌우확장/frames/frame_*.png</c>를 그대로 복사한다.</item>
    /// </list>
    /// 여러 번 눌러도 같은 것이 나온다 (덮어쓴다). 원본 폴더는 읽기만 한다. 가져온 곳은 <c>Art/Characters/출처.txt</c>에 적는다.
    /// </summary>
    public static class PdArtImporter
    {
        const string PrefKey = "PD.DesignFolder";
        const string CharDir = "Assets/_Project/Art/Characters";
        const string BgDir = "Assets/_Project/Art/UI/PinballBg";
        static readonly string[] BgSource = { "Art", "UI", "핀볼_사제_45컷_좌우확장", "frames" };
        static readonly Regex BgFrame = new Regex("^frame_[0-9]{3}\\.png$");
        const int Grid = 4;                       // codex16: 4 × 4칸
        const byte AlphaCut = 8;                  // 이보다 옅은 칸은 가장자리로 본다

        static readonly Regex CastData = new Regex("\"([a-z]+)\": \\{\"src\": \"data:image/webp;base64,[A-Za-z0-9+/=]*\", \"fw\": ([0-9.]+), \"fh\": ([0-9.]+), \"ax\": ([0-9.]+), \"ay\": ([0-9.]+), \"k\": ([0-9.]+)\\}");

        [MenuItem("PD/Import Design Art")]
        public static void Import()
        {
            try
            {
                string root = DesignFolder();
                if (root == null) return;
                string castJs = Path.Combine(root, "Build", "js", "art", "cast_img.js");
                string srcDir = Path.Combine(root, "Art", "Character", "source", "codex16");
                if (!File.Exists(castJs) || !Directory.Exists(srcDir)) throw new InvalidOperationException("설계도 폴더에 " + castJs + " 또는 " + srcDir + "가 없다");
                Dictionary<string, double> keyOf = DesignHeights(File.ReadAllText(castJs, Encoding.UTF8));
                if (keyOf.Count == 0) throw new InvalidOperationException("cast_img.js에서 캐릭터의 크기를 읽지 못했다");
                Directory.CreateDirectory(CharDir);
                var made = new List<string>();
                var src = new StringBuilder();
                src.AppendLine("PD/Import Design Art가 만든 그림 (임시, U4-b). 원본 폴더: " + root);
                src.AppendLine("{ID}.png ← Art/Character/source/codex16/{ID}.png (4 × 4칸의 1칸 = 대기 첫 칸, 투명한 가장자리를 뗌, 높이 = Build/js/art/cast_img.js의 fh × k)");
                foreach (var kv in keyOf)
                {
                    string file = Path.Combine(srcDir, kv.Key + ".png");
                    if (!File.Exists(file))
                    {
                        Debug.LogWarning("[PD] 원본이 없다: " + file);
                        continue;
                    }
                    int height = Math.Max(1, (int)Math.Round(kv.Value));
                    byte[] png = IdleFrame(File.ReadAllBytes(file), height);
                    if (png == null)
                    {
                        Debug.LogWarning("[PD] 그림을 읽지 못했다: " + file);
                        continue;
                    }
                    File.WriteAllBytes(Path.Combine(CharDir, kv.Key + ".png"), png);
                    made.Add(kv.Key);
                    src.AppendLine(kv.Key + ".png: 높이 " + height + " (fh × k = " + JsNum.ToString(kv.Value) + ")");
                }
                File.WriteAllText(Path.Combine(CharDir, "출처.txt"), src.ToString(), new UTF8Encoding(false));
                List<string> bg = CopyPinballBg(root);
                AssetDatabase.Refresh();
                foreach (string id in made)
                {
                    var imp = AssetImporter.GetAtPath(CharDir + "/" + id + ".png") as TextureImporter;
                    if (imp == null) continue;
                    imp.textureType = TextureImporterType.Sprite;   // 2의 거듭제곱으로 늘이지 않는다
                    imp.alphaIsTransparency = true;
                    imp.mipmapEnabled = false;
                    imp.SaveAndReimport();
                }
                foreach (string file in bg)
                {
                    var imp = AssetImporter.GetAtPath(BgDir + "/" + file) as TextureImporter;
                    if (imp == null) continue;
                    imp.textureType = TextureImporterType.Sprite;   // 2의 거듭제곱으로 늘이지 않는다 (496 × 640 그대로)
                    imp.alphaIsTransparency = true;
                    imp.mipmapEnabled = false;
                    imp.SaveAndReimport();
                }
                Debug.Log("[PD] 캐릭터 그림 " + made.Count + "개를 " + CharDir + "에, 사제 배경 " + bg.Count + "컷을 " + BgDir + "에 만들었다. 메뉴 PD/Build Scenes를 다시 누르면 로비와 인트로가 쓴다.");
                EditorUtility.DisplayDialog("PD/Import Design Art", "캐릭터 그림 " + made.Count + "개, 사제 배경 " + bg.Count + "컷을 만들었다.\n이어서 PD/Build Scenes를 누른다.", "확인");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("PD/Import Design Art", "그림을 가져오지 못했다: " + e.Message, "확인");
            }
        }

        /// <summary>사제 배경 컷을 그대로 복사한다 (바이트 그대로). 복사한 파일 이름들.</summary>
        static List<string> CopyPinballBg(string root)
        {
            var copied = new List<string>();
            string dir = root;
            foreach (string part in BgSource) dir = Path.Combine(dir, part);
            if (!Directory.Exists(dir))
            {
                Debug.LogWarning("[PD] 사제 배경의 원본 폴더가 없다: " + dir);
                return copied;
            }
            Directory.CreateDirectory(BgDir);
            var names = new List<string>();
            foreach (string f in Directory.GetFiles(dir, "frame_*.png"))
            {
                string name = Path.GetFileName(f);
                if (BgFrame.IsMatch(name)) names.Add(name);
            }
            names.Sort(StringComparer.Ordinal);
            var src = new StringBuilder();
            src.AppendLine("PD/Import Design Art가 복사한 그림 (U4-c). 원본 폴더: " + dir);
            src.AppendLine("frame_###.png ← " + string.Join("/", BgSource) + "/frame_###.png (바이트 그대로). HTML 빌드의 Build/sprites/pinball/frame_###.webp는 같은 폴더의 webp/와 같은 파일이다.");
            foreach (string name in names)
            {
                File.Copy(Path.Combine(dir, name), Path.Combine(BgDir, name), true);
                copied.Add(name);
            }
            src.AppendLine(copied.Count + "컷");
            File.WriteAllText(Path.Combine(BgDir, "출처.txt"), src.ToString(), new UTF8Encoding(false));
            return copied;
        }

        /// <summary>설계도 폴더: 지난번에 고른 곳 → ~/Documents/Pachinko Dungeon → 고르기.</summary>
        static string DesignFolder()
        {
            string saved = EditorPrefs.GetString(PrefKey, "");
            if (IsDesignFolder(saved)) return saved;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            foreach (string guess in new[] { Path.Combine(home, "Documents", "Pachinko Dungeon"), Path.Combine(home, "Pachinko Dungeon") })
            {
                if (!IsDesignFolder(guess)) continue;
                EditorPrefs.SetString(PrefKey, guess);
                return guess;
            }
            string picked = EditorUtility.OpenFolderPanel("설계도 폴더 (Pachinko Dungeon)를 고른다", home, "");
            if (string.IsNullOrEmpty(picked)) return null;
            if (!IsDesignFolder(picked)) throw new InvalidOperationException("Build/js/art/cast_img.js가 있는 설계도 폴더가 아니다: " + picked);
            EditorPrefs.SetString(PrefKey, picked);
            return picked;
        }

        static bool IsDesignFolder(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "Build", "js", "art", "cast_img.js"));
        }

        /// <summary>cast_img.js의 DATA: ID → fh × k (설계 단위의 키).</summary>
        static Dictionary<string, double> DesignHeights(string js)
        {
            var d = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (Match m in CastData.Matches(js))
            {
                string id = m.Groups[1].Value;
                if (!d.ContainsKey(id)) d[id] = JsNum.Parse(m.Groups[3].Value) * JsNum.Parse(m.Groups[6].Value);
            }
            return d;
        }

        /// <summary>4 × 4칸 시트의 1칸을 잘라 투명한 가장자리를 떼고 높이 height로 늘이거나 줄인 PNG.</summary>
        static byte[] IdleFrame(byte[] sheetPng, int height)
        {
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!sheet.LoadImage(sheetPng)) return null;
                int W = sheet.width, H = sheet.height, cw = W / Grid, ch = H / Grid;
                Color32[] all = sheet.GetPixels32();       // 아래 줄부터
                // 1칸(위 왼쪽)을 위 줄부터의 배열로
                var cell = new Color32[cw * ch];
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++) cell[y * cw + x] = all[(H - 1 - y) * W + x];
                int x0 = cw, y0 = ch, x1 = -1, y1 = -1;
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        if (cell[y * cw + x].a <= AlphaCut) continue;
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
                if (x1 < 0) return null;
                int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
                int oh = height, ow = Math.Max(1, (int)Math.Round(bw * (double)height / bh));
                var outPx = new Color32[ow * oh];
                for (int oy = 0; oy < oh; oy++)
                    for (int ox = 0; ox < ow; ox++)
                    {
                        // 겹선형: 출력 칸의 가운데를 원본 좌표로
                        double sx = x0 + (ox + 0.5) * bw / ow - 0.5, sy = y0 + (oy + 0.5) * bh / oh - 0.5;
                        Color32 c = Sample(cell, cw, ch, sx, sy);
                        outPx[(oh - 1 - oy) * ow + ox] = c;   // 다시 아래 줄부터
                    }
                var outTex = new Texture2D(ow, oh, TextureFormat.RGBA32, false);
                try
                {
                    outTex.SetPixels32(outPx);
                    outTex.Apply();
                    return outTex.EncodeToPNG();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(outTex);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }

        static Color32 Sample(Color32[] px, int w, int h, double x, double y)
        {
            int xa = (int)Math.Floor(x), ya = (int)Math.Floor(y);
            double fx = x - xa, fy = y - ya;
            double r = 0, g = 0, b = 0, a = 0;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    int xx = Math.Min(w - 1, Math.Max(0, xa + i)), yy = Math.Min(h - 1, Math.Max(0, ya + j));
                    double wt = (i == 0 ? 1 - fx : fx) * (j == 0 ? 1 - fy : fy);
                    Color32 c = px[yy * w + xx];
                    double al = c.a * wt;                      // 투명한 칸의 색이 번지지 않게 알파를 곱해 섞는다
                    r += c.r * al;
                    g += c.g * al;
                    b += c.b * al;
                    a += al;
                }
            if (a <= 0) return new Color32(0, 0, 0, 0);
            return new Color32((byte)Math.Round(r / a), (byte)Math.Round(g / a), (byte)Math.Round(b / a), (byte)Math.Round(a));
        }
    }
}

using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-d2: 던전 장면의 바닥 층을 유니티가 그리는 메시(<see cref="SceneMesh"/>)가 HTML의 캔버스와 같은 그림인가.
    /// 기준은 Tests/Golden/u4d2_pixels.json (make_u4d2.js가 몇 프레임의 그리기 글을 Chromium의 캔버스에 바닥 층만 다시 그린 것: 판 좌표 2배, 검은 바탕, 장면과 둘레 10, 8 × 8 화소의 평균 RGB).
    /// 같은 글을 <see cref="CanvasCmd"/>로 읽어 메시를 만들고, 삼각형을 화소 가운데에서 칠해(꼭짓점 색을 섞고 알파로 겹침) 같은 평균을 낸다.
    /// 안티에일리어싱과 둥근 이음, 흐린 그림자의 근사 때문에 조금 다르다: 덩이마다의 차이를 본다.
    /// </summary>
    public class SceneMeshTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4d2_pixels.json");
                return _g;
            }
        }

        static readonly HashSet<string> NumProps = new HashSet<string> { "lineWidth", "globalAlpha", "shadowBlur" };

        /// <summary>가짜 캔버스의 글 한 줄 → <see cref="CanvasCmd"/> (화면이 그리지 않는 것은 null).</summary>
        internal static List<CanvasCmd> Parse(string log)
        {
            var o = new List<CanvasCmd>();
            foreach (string ln in log.Split('\n'))
            {
                string[] p = ln.Split('|');
                string op = p[0];
                switch (op)
                {
                    case "set":
                    {
                        string v = string.Join("|", p, 2, p.Length - 2);
                        if (NumProps.Contains(p[1])) o.Add(new CanvasCmd { Op = "set", S = p[1], A = new[] { JsNum.Parse(v) } });
                        else o.Add(new CanvasCmd { Op = "set", S = p[1], V = v });
                        break;
                    }
                    case "addColorStop":
                        o.Add(new CanvasCmd { Op = op, A = new[] { JsNum.Parse(p[1]), JsNum.Parse(p[2]) }, V = string.Join("|", p, 3, p.Length - 3) });
                        break;
                    case "drawImage":
                    case "fillText":
                    case "strokeText":
                    {
                        var a = new double[p.Length - 2];
                        for (int i = 2; i < p.Length; i++) a[i - 2] = JsNum.Parse(p[i]);
                        o.Add(new CanvasCmd { Op = op, S = p[1], A = a });
                        break;
                    }
                    case "art":
                    case "light":
                    case "measureText":
                    case "icon":
                        break;
                    default:
                    {
                        var a = new double[p.Length - 1];
                        for (int i = 1; i < p.Length; i++) a[i - 1] = JsNum.Parse(p[i]);
                        o.Add(new CanvasCmd { Op = op, A = a });
                        break;
                    }
                }
            }
            return o;
        }

        /// <summary>메시를 화소 가운데에서 칠한다: 색 삼각형, 그다음 그림자 그림 (가장 가까운 화소). 검은 바탕, 알파로 겹침.</summary>
        internal static float[] Raster(SceneMesh m, int S, double X0, double Y0, double spanW, double spanH, out int W, out int H)
        {
            W = (int)Math.Round(spanW * S);
            H = (int)Math.Round(spanH * S);
            var px = new float[W * H * 3];
            int w = W, h = H;
            Action<List<SceneMesh.Vtx>, bool> draw = (tris, img) =>
            {
                for (int t = 0; t + 2 < tris.Count; t += 3)
                {
                    SceneMesh.Vtx a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    double ax = (a.X - X0) * S, ay = (a.Y - Y0) * S, bx = (b.X - X0) * S, by = (b.Y - Y0) * S, cx = (c.X - X0) * S, cy = (c.Y - Y0) * S;
                    double area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                    if (Math.Abs(area) < 1e-12) continue;
                    int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
                    int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            double qx = x + 0.5, qy = y + 0.5;
                            double w0 = ((bx - qx) * (cy - qy) - (by - qy) * (cx - qx)) / area;
                            double w1 = ((cx - qx) * (ay - qy) - (cy - qy) * (ax - qx)) / area;
                            double w2 = 1 - w0 - w1;
                            if (w0 < -1e-9 || w1 < -1e-9 || w2 < -1e-9) continue;
                            double r = a.R * w0 + b.R * w1 + c.R * w2, g = a.G * w0 + b.G * w1 + c.G * w2, bl = a.B * w0 + b.B * w1 + c.B * w2, al = a.A * w0 + b.A * w1 + c.A * w2;
                            if (img)
                            {
                                double u = a.U * w0 + b.U * w1 + c.U * w2, v = a.V * w0 + b.V * w1 + c.V * w2;
                                int ix = Math.Max(0, Math.Min(27, (int)Math.Floor(u * 28))), iy = Math.Max(0, Math.Min(9, (int)Math.Floor(v * 10)));
                                char ch = DungeonSession.ShadowPixels[iy][ix];
                                double ta = ch == 'a' ? 70 / 255.0 : ch == 'b' ? 105 / 255.0 : 0;
                                r = 20 / 255.0; g = 16 / 255.0; bl = 28 / 255.0; al *= ta;
                            }
                            int i = (y * w + x) * 3;
                            px[i] = (float)(r * al + px[i] * (1 - al));
                            px[i + 1] = (float)(g * al + px[i + 1] * (1 - al));
                            px[i + 2] = (float)(bl * al + px[i + 2] * (1 - al));
                        }
                }
            };
            draw(m.Tris, false);
            draw(m.ImgTris, true);
            return px;
        }

        [Test]
        public void BackLayerLooksLikeChromium()
        {
            int n = 0;
            double worstMean = 0;
            foreach (JObject s in (JArray)G["samples"])
            {
                var mesh = new SceneMesh { DevicePerUnit = (int)s["scale"] };
                mesh.Build(Parse((string)s["log"]), 1);
                int W, H, S = (int)s["scale"], B = (int)s["block"];
                double X0 = (double)s["x0"], Y0 = (double)s["y0"];
                float[] px = Raster(mesh, S, X0, Y0, (double)s["w"], (double)s["h"], out W, out H);
                int bw = (int)s["bw"], bh = (int)s["bh"];
                byte[] want = Convert.FromBase64String((string)s["rgb"]);
                Assert.AreEqual(bw * bh * 3, want.Length);
                double sum = 0;
                int big = 0, worst = 0, wx = 0, wy = 0;
                for (int by = 0; by < bh; by++)
                    for (int bx = 0; bx < bw; bx++)
                        for (int ch = 0; ch < 3; ch++)
                        {
                            double acc = 0;
                            int k = 0;
                            for (int y = by * B; y < Math.Min(H, by * B + B); y++)
                                for (int x = bx * B; x < Math.Min(W, bx * B + B); x++)
                                {
                                    acc += px[(y * W + x) * 3 + ch];
                                    k++;
                                }
                            int got = (int)Math.Round(acc / k * 255), d = Math.Abs(got - want[(by * bw + bx) * 3 + ch]);
                            sum += d;
                            if (d > 12) big++;
                            if (d > worst) { worst = d; wx = bx; wy = by; }
                        }
                double mean = sum / (bw * bh * 3);
                worstMean = Math.Max(worstMean, mean);
                Console.WriteLine(s["kind"] + " (" + s["run"] + " 프레임 " + s["frame"] + "): 평균 차이 " + mean.ToString("0.000") + ", 12 넘는 칸 " + big + " / " + bw * bh * 3
                    + ", 가장 큰 차이 " + worst + " (덩이 " + wx + ", " + wy + " = 판 " + (X0 + wx * B / (double)S) + ", " + (Y0 + wy * B / (double)S) + "), 삼각형 " + mesh.Tris.Count / 3 + " + 그림 " + mesh.ImgTris.Count / 3);
                Assert.That(mean, Is.LessThan(1.5), "평균 차이 " + s["kind"]);
                Assert.That(worst, Is.LessThanOrEqualTo(12), "가장 크게 다른 덩이 " + s["kind"]);
                n++;
            }
            Assert.That(n, Is.GreaterThanOrEqualTo(10));
        }

        /// <summary>볼록 자르기와 그라데이션의 단위 확인: 반쯤 잘린 사각형, 선형 그라데이션의 가운데 색, 투명한 칠은 삼각형이 없다.</summary>
        [Test]
        public void Basics()
        {
            var rec = new CanvasRec();
            rec.Layer(1);
            rec.Save();
            rec.BeginPath();
            rec.Rect(0, 0, 10, 10);
            rec.Clip();
            rec.FillStyle = "#ff0000";
            rec.FillRect(5, 5, 10, 10);
            int g = rec.CreateLinearGradient(0, 0, 10, 0);
            rec.AddColorStop(g, 0, "#000000");
            rec.AddColorStop(g, 1, "#ffffff");
            rec.FillGradient(g);
            rec.FillRect(0, 0, 10, 2);
            rec.FillStyle = "rgba(1,2,3,0)";
            rec.FillRect(0, 0, 10, 10);
            rec.Restore();
            var m = new SceneMesh();
            m.Build(rec.Cmds, 1);
            double area = 0;
            for (int i = 0; i < 6 && i < m.Tris.Count; i += 3)
            {
                SceneMesh.Vtx a = m.Tris[i], b = m.Tris[i + 1], c = m.Tris[i + 2];
                area += Math.Abs((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X)) / 2;
                Assert.AreEqual(1f, a.R);
            }
            Assert.AreEqual(25, area, 1e-9, "잘린 빨간 사각형의 넓이");
            bool mid = false;
            for (int i = 6; i < m.Tris.Count; i++)
                if (Math.Abs(m.Tris[i].X - 5) < 1e-9) { Assert.AreEqual(0.5f, m.Tris[i].R, 1e-6); mid = true; }
            Assert.IsTrue(mid, "그라데이션의 가운데 꼭짓점");
            foreach (SceneMesh.Vtx v in m.Tris) Assert.That(v.A, Is.GreaterThan(0f));
            var none = new SceneMesh();
            none.Build(rec.Cmds, 0);
            Assert.AreEqual(0, none.Tris.Count, "층 0에는 그린 것이 없다");
        }
    }
}

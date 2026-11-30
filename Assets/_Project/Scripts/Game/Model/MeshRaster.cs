using System;
using System.Collections.Generic;

namespace PD.Game
{
    /// <summary>
    /// <see cref="SceneMesh"/>의 삼각형을 CPU로 칠해 RGBA 그림(곱하지 않은 알파, 첫 줄이 위)을 만든다. HTML fx.js가 작은 캔버스에 한 번 그려 두고 찍는 그림
    /// (seal, plate 등: <see cref="FxSprites"/>)을 같은 그리는 코드(<see cref="CanvasRec"/>)로 만들려고 둔다. ss × ss 표본으로 가장자리를 부드럽게 한다.
    /// 섞기: 보통(source-over)과 lighter(더하기). 그림 덩이(텍스처)는 <see cref="FxSprites.Bitmap"/>의 것을 쌍선형으로.
    /// </summary>
    public static class MeshRaster
    {
        public static byte[] Render(SceneMesh m, int w, int h, int ss)
        {
            int W = w * ss, H = h * ss;
            var buf = new float[W * H * 4];               // 곱한 알파
            var bitmaps = new Dictionary<string, Tuple<byte[], int, int>>(StringComparer.Ordinal);
            foreach (SceneMesh.Run run in m.Runs)
            {
                Tuple<byte[], int, int> bmp = null;
                if (run.Tex.Length > 0)
                {
                    if (!bitmaps.TryGetValue(run.Tex, out bmp))
                    {
                        int bw, bh;
                        byte[] b = FxSprites.Bitmap(run.Tex, out bw, out bh);
                        bitmaps[run.Tex] = bmp = b != null ? Tuple.Create(b, bw, bh) : null;
                    }
                    if (bmp == null) continue;
                }
                List<SceneMesh.Vtx> tris = run.Tris;
                for (int t = 0; t + 2 < tris.Count; t += 3)
                {
                    SceneMesh.Vtx a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    double ax = a.X * ss, ay = a.Y * ss, bx = b.X * ss, by = b.Y * ss, cx = c.X * ss, cy = c.Y * ss;
                    double area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                    if (Math.Abs(area) < 1e-12) continue;
                    int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
                    int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            double w0, w1, w2;
                            if (!Inside(ax, ay, bx, by, cx, cy, x + 0.5, y + 0.5, area, out w0, out w1, out w2)) continue;
                            double r = a.R * w0 + b.R * w1 + c.R * w2, g = a.G * w0 + b.G * w1 + c.G * w2, bl = a.B * w0 + b.B * w1 + c.B * w2, al = a.A * w0 + b.A * w1 + c.A * w2;
                            if (bmp != null)
                            {
                                double u = a.U * w0 + b.U * w1 + c.U * w2, v = a.V * w0 + b.V * w1 + c.V * w2;
                                double[] tc = Bilinear(bmp.Item1, bmp.Item2, bmp.Item3, u, v);
                                r *= tc[0]; g *= tc[1]; bl *= tc[2]; al *= tc[3];
                            }
                            if (al <= 0) continue;
                            int i = (y * W + x) * 4;
                            if (run.Add)
                            {
                                buf[i] = (float)Math.Min(1, buf[i] + r * al);
                                buf[i + 1] = (float)Math.Min(1, buf[i + 1] + g * al);
                                buf[i + 2] = (float)Math.Min(1, buf[i + 2] + bl * al);
                                buf[i + 3] = (float)Math.Min(1, buf[i + 3] + al);
                            }
                            else
                            {
                                buf[i] = (float)(r * al + buf[i] * (1 - al));
                                buf[i + 1] = (float)(g * al + buf[i + 1] * (1 - al));
                                buf[i + 2] = (float)(bl * al + buf[i + 2] * (1 - al));
                                buf[i + 3] = (float)(al + buf[i + 3] * (1 - al));
                            }
                        }
                }
            }
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double r = 0, g = 0, b = 0, a = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            int i = ((y * ss + sy) * W + x * ss + sx) * 4;
                            r += buf[i];
                            g += buf[i + 1];
                            b += buf[i + 2];
                            a += buf[i + 3];
                        }
                    int n = ss * ss, o = (y * w + x) * 4;
                    if (a <= 0) continue;
                    px[o] = B(r / a * 255);
                    px[o + 1] = B(g / a * 255);
                    px[o + 2] = B(b / a * 255);
                    px[o + 3] = B(a / n * 255);
                }
            return px;
        }

        /// <summary>
        /// 점 (qx, qy)가 삼각형 안인가와 무게 (w0, w1, w2). 변 위의 점은 위·왼쪽 규칙처럼 이웃한 두 삼각형 중 하나에만 넣는다
        /// (같은 변을 나누는 두 삼각형이 둘 다 칠하면 더하기(lighter)에서 대각선이 밝게 남는다). area = (b − a) × (c − a).
        /// </summary>
        public static bool Inside(double ax, double ay, double bx, double by, double cx, double cy, double qx, double qy, double area, out double w0, out double w1, out double w2)
        {
            double e0 = (bx - qx) * (cy - qy) - (by - qy) * (cx - qx);
            double e1 = (cx - qx) * (ay - qy) - (cy - qy) * (ax - qx);
            double e2 = (ax - qx) * (by - qy) - (ay - qy) * (bx - qx);
            w0 = e0 / area;
            w1 = e1 / area;
            w2 = e2 / area;
            double s = area > 0 ? 1 : -1;
            return EdgeIn(e0 * s, bx, by, cx, cy, s) && EdgeIn(e1 * s, cx, cy, ax, ay, s) && EdgeIn(e2 * s, ax, ay, bx, by, s);
        }

        static bool EdgeIn(double e, double px, double py, double qx, double qy, double s)
        {
            if (e > 0) return true;
            if (e < 0) return false;
            double dx = (qx - px) * s, dy = (qy - py) * s;
            return dy > 0 || (dy == 0 && dx > 0);
        }

        static byte B(double v)
        {
            return (byte)Math.Max(0, Math.Min(255, Math.Round(v)));
        }

        /// <summary>RGBA(곱하지 않은 알파) 그림의 쌍선형 표본 (가장자리 붙잡기). 색은 알파로 무게를 둔다.</summary>
        public static double[] Bilinear(byte[] p, int w, int h, double u, double v)
        {
            double fx = u * w - 0.5, fy = v * h - 0.5;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            double tx = fx - x0, ty = fy - y0;
            double r = 0, g = 0, b = 0, a = 0;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    int xx = Math.Max(0, Math.Min(w - 1, x0 + i)), yy = Math.Max(0, Math.Min(h - 1, y0 + j));
                    double k = (i == 1 ? tx : 1 - tx) * (j == 1 ? ty : 1 - ty), al = p[(yy * w + xx) * 4 + 3] / 255.0;
                    r += p[(yy * w + xx) * 4] / 255.0 * al * k;
                    g += p[(yy * w + xx) * 4 + 1] / 255.0 * al * k;
                    b += p[(yy * w + xx) * 4 + 2] / 255.0 * al * k;
                    a += al * k;
                }
            return a > 0 ? new[] { r / a, g / a, b / a, a } : new double[] { 0, 0, 0, 0 };
        }
    }
}

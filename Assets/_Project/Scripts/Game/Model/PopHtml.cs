using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PD.Game
{
    /// <summary>팝업 몸의 한 덩이 (HTML의 &lt;p class="…"&gt;, &lt;div class="endballs"&gt; 또는 &lt;ul class="rwlist"&gt;).</summary>
    public sealed class PopBlock
    {
        public string Kind;                          // endline, endballs, firstline, endcp, popnote, popline, chainline, growline, rwlist
        public string Rich = "";                     // UI Toolkit의 글 (rich text)
        public readonly List<string> Cells = new List<string>();   // endballs: [small, 값, small, 값]. rwlist: [아이콘, 이름, 수]씩
        public readonly List<string> Grow = new List<string>();    // growline의 버튼 (gacha, chars, inv)
        public readonly List<string> GrowLabel = new List<string>();   // 그 버튼의 글 ("뽑기 3", "강화", "장비")
    }

    /// <summary>
    /// session이 만든 팝업의 HTML(game.js의 openDungeonEnd·openPause와 같은 글)을 덩이로 나눠 UI Toolkit의 글로 바꾼다.
    /// 쓰는 태그만 안다: p·div의 class, b, span(class sky, tag-first), i(class band …, cnt), small, button(data-grow), {ico:ball}, ul class="rwlist"의 li (반복 던전·탑의 결과, U5-c2).
    /// </summary>
    public static class PopHtml
    {
        public static List<PopBlock> Blocks(string html)
        {
            var list = new List<PopBlock>();
            int at = 0;
            while (at < html.Length)
            {
                Match m = Regex.Match(html.Substring(at), "^<(p|div|ul) class=\"([a-z]+)\">");
                if (!m.Success) break;
                string tag = m.Groups[1].Value, kind = m.Groups[2].Value;
                int start = at + m.Length, end = FindClose(html, start, tag);
                string inner = html.Substring(start, end - start);
                at = end + tag.Length + 3;
                var b = new PopBlock { Kind = kind };
                if (kind == "rwlist")
                {
                    // 받은 것의 목록 (HTML gotRows: <li>아이콘 이름<b>수</b></li>): 칸은 [아이콘, 이름, 수]씩
                    foreach (Match c in Regex.Matches(inner, "<li>(?:\\{ico:([a-z_]+)\\}|<canvas[^>]*data-ico=\"([a-z_]+)\"[^>]*></canvas>) ?(.*?)<b>(.*?)</b></li>"))
                    {
                        b.Cells.Add(c.Groups[1].Success ? c.Groups[1].Value : c.Groups[2].Value);
                        b.Cells.Add(c.Groups[3].Value.Trim());
                        b.Cells.Add(c.Groups[4].Value);
                    }
                }
                else if (kind == "endballs")
                {
                    foreach (Match c in Regex.Matches(inner, "<small>(.*?)</small><b>(.*?)</b>"))
                    {
                        b.Cells.Add(c.Groups[1].Value);
                        b.Cells.Add(Regex.Replace(c.Groups[2].Value, "\\{ico:[a-z]+\\} ?", ""));
                    }
                }
                else
                {
                    foreach (Match g in Regex.Matches(inner, "<button[^>]*data-grow=\"([a-z]+)\"[^>]*>(.*?)</button>"))
                    {
                        b.Grow.Add(g.Groups[1].Value);
                        b.GrowLabel.Add(Regex.Replace(g.Groups[2].Value, "<[^>]+>", ""));
                    }
                    string s = Regex.Replace(inner, "<button[^>]*>.*?</button>", "");
                    s = Regex.Replace(s, "<span class=\"sky\">(.*?)</span>", "  <color=#7FD0FF>$1</color>");
                    s = Regex.Replace(s, "<span class=\"tag-first\">(.*?)</span>", " <color=#E6C272><b>[$1]</b></color>");
                    s = Regex.Replace(s, "<i class=\"band low\">(.*?)</i>", "<color=#7FD0FF><b>$1</b></color>");
                    s = Regex.Replace(s, "<i class=\"band similar\">(.*?)</i>", "<color=#E6C272><b>$1</b></color>");
                    s = Regex.Replace(s, "<i class=\"band high\">(.*?)</i>", "<color=#6FE08F><b>$1</b></color>");
                    s = Regex.Replace(s, "<span>(.*?)</span>", kind == "endline" ? "\n<size=13><color=#9AA6CF>$1</color></size>" : "$1   ");
                    s = Regex.Replace(s, "<b>(.*?)</b>", kind == "endcp" ? "<color=#F6ECD6>$1</color>" : "<b>$1</b>");
                    s = Regex.Replace(s, "</?(?:p|div|span|i|small|button|canvas)\\b[^>]*>", "");   // 남은 HTML 태그 (rich text의 b, color, size는 둔다)
                    b.Rich = s.Trim();
                }
                list.Add(b);
            }
            return list;
        }

        static int FindClose(string html, int from, string tag)
        {
            int depth = 1, i = from;
            string open = "<" + tag, close = "</" + tag + ">";
            while (i < html.Length)
            {
                int o = html.IndexOf(open, i, StringComparison.Ordinal), c = html.IndexOf(close, i, StringComparison.Ordinal);
                if (c < 0) return html.Length;
                if (o >= 0 && o < c)
                {
                    depth++;
                    i = o + open.Length;
                }
                else
                {
                    depth--;
                    if (depth == 0) return c;
                    i = c + close.Length;
                }
            }
            return html.Length;
        }
    }
}

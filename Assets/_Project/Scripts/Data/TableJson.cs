using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace PD.Data
{
    /// <summary>
    /// 표 하나(JSON 글)를 읽는다. HTML의 <c>JSON.parse</c>와 같은 값이 나오게 맞춘 설정이다.
    /// <list type="bullet">
    /// <item>날짜처럼 보이는 글을 날짜로 바꾸지 않는다 (JS는 글 그대로 둔다).</item>
    /// <item>소수는 double로 읽는다 (JS의 number). 정수는 long으로 남지만 값은 같다.</item>
    /// <item>같은 열쇠가 두 번 나오면 뒤의 것 (JS와 같다).</item>
    /// </list>
    /// </summary>
    public static class TableJson
    {
        static readonly JsonLoadSettings LoadSettings = new JsonLoadSettings
        {
            CommentHandling = CommentHandling.Ignore,
            LineInfoHandling = LineInfoHandling.Ignore,
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Replace,
        };

        public static JToken Parse(string json)
        {
            using (var sr = new StringReader(json))
            using (var reader = new JsonTextReader(sr))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.FloatParseHandling = FloatParseHandling.Double;
                reader.MaxDepth = 256;
                JToken token = JToken.ReadFrom(reader, LoadSettings);
                // 글 뒤에 다른 것이 남았으면 JSON.parse처럼 틀린 글로 본다
                while (reader.Read())
                {
                    if (reader.TokenType != JsonToken.Comment)
                        throw new JsonReaderException("표의 JSON 뒤에 다른 글이 있다");
                }
                return token;
            }
        }
    }
}

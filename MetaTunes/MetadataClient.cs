using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace MetaTunes
{
    /// <summary>設定に従ってAPIを呼び出し、iTunesの項目名をキーにした値を返す</summary>
    public class MetadataClient
    {
        private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        private readonly ApiConfig _config;
        private readonly Func<string, IDictionary<string, string>, string> _get;

        public MetadataClient(ApiConfig config) : this(config, _HttpGet) { }

        /// <param name="get">URLとヘッダーを受け取り、レスポンス本文を返す関数</param>
        public MetadataClient(ApiConfig config, Func<string, IDictionary<string, string>, string> get) {
            _config = config;
            _get = get;
        }

        /// <summary>再生中のトラックの情報から検索語を作る</summary>
        public string BuildQuery(string title, string artist, string album) {
            return _Expand(_config.Query, new Dictionary<string, string> {
                { "title", title }, { "artist", artist }, { "album", album }
            }).Trim();
        }

        /// <returns>見つからなければ null。値が取れなかった項目は空文字になる。</returns>
        public IDictionary<string, string> Find(string query) {
            var variables = new Dictionary<string, string> { { "query", query } };

            foreach (var request in _config.Requests) {
                var headers = request.Headers.ToDictionary(h => h.Key, h => _Expand(h.Value, variables));
                var body = _get(_BuildUrl(request, variables), headers);
                var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(body);

                var item = request.Result.Find(json).FirstOrDefault();
                if (item != null) {
                    return ApiConfig.FieldNames.ToDictionary(
                        name => name,
                        name => request.Fields.ContainsKey(name) ? _Read(name, request.Fields[name], item) : "");
                }
            }
            return null;
        }

        private static string _BuildUrl(ApiRequest request, IDictionary<string, string> variables) {
            var url = _Expand(request.Url, variables, Uri.EscapeDataString);
            if (request.Params.Count == 0) {
                return url;
            }
            var query = String.Join("&", request.Params.Select(p =>
                Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(_Expand(p.Value, variables))));
            return url + (url.Contains("?") ? "&" : "?") + query;
        }

        private static string _Read(string name, FieldMapping field, object item) {
            var text = field.Value ?? String.Join(field.Separator, field.Path.Find(item)
                .Where(value => field.Where.All(w => _HasType(value, w.Key, w.Value)))
                .SelectMany(value => field.Select.Find(value))
                .Select(JsonPath.ToText)
                .Where(value => !String.IsNullOrEmpty(value)));

            foreach (var pair in field.Replace) {
                text = text.Replace(pair.Key, pair.Value);
            }
            // "2016-02-20" のような日付から年だけを取り出す
            return name == "year" ? Regex.Match(text, "[0-9]{4}").Value : text;
        }

        private static bool _HasType(object value, string path, string type) {
            var target = new JsonPath(path).Find(value).FirstOrDefault();
            return type == "number" ? JsonPath.IsNumber(target) : target is string;
        }

        /// <summary>${query} などの変数と、${env:NAME} 形式の環境変数を展開する</summary>
        private static string _Expand(string template, IDictionary<string, string> variables, Func<string, string> escape = null) {
            return Regex.Replace(template, @"\$\{(env:)?([^}]*)\}", match => {
                var name = match.Groups[2].Value;
                string value;
                if (match.Groups[1].Success) {
                    value = Environment.GetEnvironmentVariable(name);
                    if (String.IsNullOrWhiteSpace(value)) {
                        throw new ConfigException("環境変数 " + name + " が設定されていません。");
                    }
                    value = value.Trim();
                } else if (!variables.TryGetValue(name, out value)) {
                    throw new ConfigException("設定ファイルに不明な変数があります: " + match.Value);
                }
                value = value ?? "";
                return escape == null ? value : escape(value);
            });
        }

        private static string _HttpGet(string url, IDictionary<string, string> headers) {
            using (var request = new HttpRequestMessage(HttpMethod.Get, url)) {
                foreach (var header in headers) {
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
                using (var response = _http.SendAsync(request).GetAwaiter().GetResult()) {
                    response.EnsureSuccessStatusCode();
                    return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                }
            }
        }
    }
}

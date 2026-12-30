using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace MetaTunes
{
    /// <summary>
    /// APIの呼び出し方と、レスポンスからiTunesの項目への対応付けを表す設定。
    /// 書式は README.md を参照。
    /// </summary>
    public class ApiConfig
    {
        public const string PathVariable = "METATUNES_CONFIG";

        /// <summary>設定ファイルで使えるiTunesの項目名</summary>
        public static readonly string[] FieldNames = {
            "title", "artist", "album", "grouping", "composer", "genre", "comment", "year", "artwork"
        };

        public string Name { get; private set; }
        public string Query { get; private set; }
        public IDictionary<string, string> Labels { get; private set; }

        /// <summary>上から順に試し、最初に見つかった結果を使う</summary>
        public IList<ApiRequest> Requests { get; private set; }

        /// <summary>
        /// 環境変数 METATUNES_CONFIG、なければ %APPDATA%\MetaTunes\config.json
        /// </summary>
        public static string DefaultPath {
            get {
                var path = Environment.GetEnvironmentVariable(PathVariable);
                return !String.IsNullOrWhiteSpace(path)
                    ? path.Trim()
                    : Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "MetaTunes", "config.json");
            }
        }

        public static ApiConfig Load(string path) {
            if (!File.Exists(path)) {
                throw new ConfigException("設定ファイルがありません: " + path);
            }
            return Parse(File.ReadAllText(path));
        }

        public static ApiConfig Parse(string json) {
            object parsed;
            try {
                parsed = new JavaScriptSerializer().DeserializeObject(json);
            } catch (ArgumentException e) {
                throw new ConfigException("設定ファイルのJSONが不正です: " + e.Message);
            } catch (InvalidOperationException e) {
                throw new ConfigException("設定ファイルのJSONが不正です: " + e.Message);
            }
            var root = _Object(parsed, "設定ファイル");

            var config = new ApiConfig {
                Name = _String(root, "name") ?? "API",
                Query = _String(root, "query") ?? "${title} ${artist}",
                Labels = _StringMap(root, "labels"),
            };
            _CheckFieldNames(config.Labels.Keys, "labels");

            // requests がなければ、トップレベルの内容だけで1回呼び出す
            object requests;
            if (!root.TryGetValue("requests", out requests)) {
                requests = new object[] { new Dictionary<string, object>() };
            }
            var list = requests as object[];
            if (list == null || list.Length == 0) {
                throw new ConfigException("requests は1件以上の配列にしてください。");
            }
            config.Requests = list
                .Select(r => _Request(root, _Object(r, "requests の要素")))
                .ToList();
            return config;
        }

        private static ApiRequest _Request(IDictionary<string, object> common, IDictionary<string, object> own) {
            var url = _String(own, "url") ?? _String(common, "url");
            if (String.IsNullOrWhiteSpace(url)) {
                throw new ConfigException("url が設定されていません。");
            }

            var fields = _Merge(_Map(common, "fields"), _Map(own, "fields"));
            if (fields.Count == 0) {
                throw new ConfigException("fields が設定されていません。");
            }
            _CheckFieldNames(fields.Keys, "fields");

            return new ApiRequest {
                Url = url,
                Params = _Merge(_StringMap(common, "params"), _StringMap(own, "params")),
                Headers = _Merge(_StringMap(common, "headers"), _StringMap(own, "headers")),
                Result = new JsonPath(_String(own, "result") ?? _String(common, "result") ?? ""),
                Fields = fields.ToDictionary(f => f.Key, f => _Field(f.Key, f.Value)),
            };
        }

        private static FieldMapping _Field(string name, object value) {
            var path = value as string;
            if (path != null) {
                return new FieldMapping { Path = new JsonPath(path) };
            }

            var map = _Object(value, "fields." + name);
            var field = new FieldMapping {
                Value = _String(map, "value"),
                Path = map.ContainsKey("path") ? new JsonPath(_String(map, "path")) : null,
                Select = new JsonPath(_String(map, "select") ?? ""),
                Where = _StringMap(map, "where"),
                Separator = _String(map, "separator") ?? " ",
                Replace = _StringMap(map, "replace"),
            };
            if ((field.Value == null) == (field.Path == null)) {
                throw new ConfigException("fields." + name + " には path か value のどちらか一方を指定してください。");
            }
            if (field.Where.Values.Any(t => t != "number" && t != "string")) {
                throw new ConfigException("fields." + name + ".where の値は number か string にしてください。");
            }
            return field;
        }

        private static void _CheckFieldNames(IEnumerable<string> names, string section) {
            var unknown = names.FirstOrDefault(n => !FieldNames.Contains(n));
            if (unknown != null) {
                throw new ConfigException(section + " に不明な項目があります: " + unknown);
            }
        }

        private static IDictionary<string, object> _Object(object value, string name) {
            var map = value as IDictionary<string, object>;
            if (map == null) {
                throw new ConfigException(name + " はJSONのオブジェクトにしてください。");
            }
            return map;
        }

        private static IDictionary<string, object> _Map(IDictionary<string, object> parent, string key) {
            object value;
            return parent.TryGetValue(key, out value) ? _Object(value, key) : new Dictionary<string, object>();
        }

        private static IDictionary<string, string> _StringMap(IDictionary<string, object> parent, string key) {
            return _Map(parent, key).ToDictionary(p => p.Key, p => {
                var text = JsonPath.ToText(p.Value);
                if (text == null) {
                    throw new ConfigException(key + "." + p.Key + " は文字列か数値にしてください。");
                }
                return text;
            });
        }

        private static string _String(IDictionary<string, object> parent, string key) {
            object value;
            if (!parent.TryGetValue(key, out value)) {
                return null;
            }
            var text = value as string;
            if (text == null) {
                throw new ConfigException(key + " は文字列にしてください。");
            }
            return text;
        }

        private static IDictionary<string, T> _Merge<T>(IDictionary<string, T> common, IDictionary<string, T> own) {
            var merged = new Dictionary<string, T>(common);
            foreach (var pair in own) {
                merged[pair.Key] = pair.Value;
            }
            return merged;
        }
    }

    public class ApiRequest
    {
        public string Url;
        public IDictionary<string, string> Params;
        public IDictionary<string, string> Headers;
        public JsonPath Result;
        public IDictionary<string, FieldMapping> Fields;
    }

    public class FieldMapping
    {
        public string Value;
        public JsonPath Path;
        public JsonPath Select = new JsonPath("");
        public IDictionary<string, string> Where = new Dictionary<string, string>();
        public string Separator = " ";
        public IDictionary<string, string> Replace = new Dictionary<string, string>();
    }

    public class ConfigException : Exception
    {
        public ConfigException(string message) : base(message) { }
    }
}

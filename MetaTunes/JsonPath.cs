using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace MetaTunes
{
    /// <summary>
    /// "result.items[0].actors[*].name" のような、JSON内の位置を表すパス。
    /// 空文字は渡された値そのものを指す。
    /// </summary>
    public class JsonPath
    {
        private static readonly Regex _Syntax =
            new Regex(@"^(?:(?:^|\.)(?<s>[^.\[\]]+)|(?<s>\[(?:\d+|\*)\]))*$");

        private readonly string[] _segments;

        public JsonPath(string path) {
            var match = _Syntax.Match(path);
            if (!match.Success) {
                throw new ConfigException("パスの書式が不正です: " + path);
            }
            _segments = match.Groups["s"].Captures.Cast<Capture>().Select(c => c.Value).ToArray();
        }

        /// <summary>一致した値をすべて返す。途中の項目がなければ空になる。</summary>
        public IEnumerable<object> Find(object json) {
            IEnumerable<object> current = new[] { json };
            foreach (var segment in _segments) {
                current = current.SelectMany(value => _Step(value, segment)).ToList();
            }
            return current.Where(value => value != null);
        }

        private static IEnumerable<object> _Step(object value, string segment) {
            if (segment[0] != '[') {
                var map = value as IDictionary<string, object>;
                object child;
                return map != null && map.TryGetValue(segment, out child)
                    ? new[] { child } : Enumerable.Empty<object>();
            }

            var array = value as object[] ?? new object[0];
            var index = segment.Substring(1, segment.Length - 2);
            return index == "*" ? array : array.Skip(int.Parse(index)).Take(1);
        }

        /// <summary>文字列・数値・真偽値を文字列にする。それ以外は null。</summary>
        public static string ToText(object value) {
            if (value is string) {
                return (string)value;
            }
            if (value is bool) {
                return (bool)value ? "true" : "false";
            }
            return IsNumber(value) ? Convert.ToString(value, CultureInfo.InvariantCulture) : null;
        }

        public static bool IsNumber(object value) {
            return value is int || value is long || value is decimal || value is double;
        }
    }
}

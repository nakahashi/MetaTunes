using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MetaTunes.Tests
{
    [TestClass()]
    public class MetadataClientTests
    {
        private const string Config = @"{
            'url': 'https://api.example.com/search',
            'params': { 'key': '${env:METATUNES_TEST_KEY}', 'q': '${query}' },
            'headers': { 'X-Key': '${env:METATUNES_TEST_KEY}' },
            'result': 'result.items[0]',
            'fields': {
                'title': 'title',
                'year': 'date',
                'album': 'info.series[0].name',
                'composer': 'no.such[0].path',
                'comment': { 'path': 'info.tags[*].name', 'separator': '/' },
                'artwork': { 'path': 'image', 'replace': { 'small': 'large' } }
            },
            'requests': [
                { 'params': { 'kind': 'a' } },
                { 'params': { 'kind': 'b' }, 'fields': {
                    'artist': { 'path': 'info.actors[*]', 'where': { 'id': 'number' }, 'select': 'name' },
                    'genre': { 'value': '固定' }
                } }
            ]
        }";

        private const string Found = @"{ 'result': { 'items': [ {
            'title': 'テスト', 'date': '2016-02-20 10:00:00', 'image': 'https://img.example.com/small.jpg',
            'info': {
                'series': [ { 'id': 1, 'name': 'シリーズ' } ],
                'tags': [ { 'name': 'x' }, { 'name': 'y' } ],
                'actors': [ { 'id': 1, 'name': '山田' }, { 'id': '1_ruby', 'name': 'やまだ' }, { 'id': 2, 'name': '鈴木' } ]
            } } ] } }";

        private const string NotFound = "{ 'result': { 'items': [] } }";

        [TestInitialize]
        public void SetUp() {
            Environment.SetEnvironmentVariable("METATUNES_TEST_KEY", "k&1");
        }

        private static string Json(string text) {
            return text.Replace('\'', '"');
        }

        private static ConfigException _ConfigError(Action action, string message) {
            try {
                action();
            } catch (ConfigException e) {
                return e;
            }
            throw new AssertFailedException("ConfigException が発生しませんでした: " + message);
        }

        [TestMethod()]
        public void 見つかるまで順に呼び出して対応付ける() {
            var urls = new List<string>();
            var client = new MetadataClient(ApiConfig.Parse(Json(Config)), (url, headers) => {
                urls.Add(url);
                Assert.AreEqual("k&1", headers["X-Key"]);
                return Json(url.Contains("kind=b") ? Found : NotFound);
            });

            var item = client.Find("a b&c");

            CollectionAssert.AreEqual(new[] {
                "https://api.example.com/search?key=k%261&q=a%20b%26c&kind=a",
                "https://api.example.com/search?key=k%261&q=a%20b%26c&kind=b",
            }, urls);
            Assert.AreEqual("テスト", item["title"]);
            Assert.AreEqual("山田 鈴木", item["artist"]);
            Assert.AreEqual("シリーズ", item["album"]);
            Assert.AreEqual("x/y", item["comment"]);
            Assert.AreEqual("固定", item["genre"]);
            Assert.AreEqual("2016", item["year"]);
            Assert.AreEqual("https://img.example.com/large.jpg", item["artwork"]);
            Assert.AreEqual("", item["composer"]);
            Assert.AreEqual("", item["grouping"]);
        }

        [TestMethod()]
        public void 見つからなければnullを返す() {
            var client = new MetadataClient(ApiConfig.Parse(Json(Config)), (url, headers) => Json(NotFound));
            Assert.IsNull(client.Find("x"));
        }

        [TestMethod()]
        public void 環境変数がなければエラーにする() {
            Environment.SetEnvironmentVariable("METATUNES_TEST_KEY", null);
            var client = new MetadataClient(ApiConfig.Parse(Json(Config)), (url, headers) => Json(Found));
            var e = _ConfigError(() => client.Find("x"), "");
            StringAssert.Contains(e.Message, "METATUNES_TEST_KEY");
        }

        [TestMethod()]
        public void トラックから検索語を作る() {
            var client = new MetadataClient(ApiConfig.Parse(Json(Config)));
            Assert.AreEqual("曲 人", client.BuildQuery("曲", "人", "盤"));
            Assert.AreEqual("曲", client.BuildQuery("曲", null, null));
        }

        [TestMethod()]
        public void 不正な設定はエラーにする() {
            foreach (var json in new[] {
                "", "[]", "{ 'url': ", "{}",
                "{ 'url': 'https://example.com' }",
                "{ 'url': 'https://example.com', 'fields': { 'titel': 'a' } }",
                "{ 'url': 'https://example.com', 'fields': { 'title': 'a[' } }",
                "{ 'url': 'https://example.com', 'fields': { 'title': {} } }",
                "{ 'url': 'https://example.com', 'fields': { 'title': 'a' }, 'requests': [] }",
            }) {
                _ConfigError(() => ApiConfig.Parse(Json(json)), json);
            }
        }

        [TestMethod()]
        public void 設定ファイルの場所を環境変数で変えられる() {
            var old = Environment.GetEnvironmentVariable(ApiConfig.PathVariable);
            try {
                Environment.SetEnvironmentVariable(ApiConfig.PathVariable, @"C:\x\my.json");
                Assert.AreEqual(@"C:\x\my.json", ApiConfig.DefaultPath);
                Environment.SetEnvironmentVariable(ApiConfig.PathVariable, null);
                StringAssert.EndsWith(ApiConfig.DefaultPath, Path.Combine("MetaTunes", "config.json"));
            } finally {
                Environment.SetEnvironmentVariable(ApiConfig.PathVariable, old);
            }
        }
    }
}

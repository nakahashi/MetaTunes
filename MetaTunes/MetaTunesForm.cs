using iTunesLib;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace MetaTunes
{
    public partial class MetaTunesForm : Form
    {
        private readonly iTunesApp _iTunes = new iTunesApp();

        /// <summary>APIから取得した1項目を表示する行</summary>
        private class ApiRow
        {
            public Label Caption;
            public TextBox Value;
            public CheckBox Save;
        }

        private readonly Dictionary<string, ApiRow> _rows;
        private string _artworkFile;

        public MetaTunesForm() {
            InitializeComponent();

            // キーは設定ファイルの fields で使う項目名
            _rows = new Dictionary<string, ApiRow> {
                { "title",    new ApiRow { Caption = label1,  Value = apiTitle,    Save = saveTitle } },
                { "artist",   new ApiRow { Caption = label3,  Value = apiArtist,   Save = saveArtist } },
                { "album",    new ApiRow { Caption = label4,  Value = apiAlbum,    Save = saveAlbum } },
                { "grouping", new ApiRow { Caption = label5,  Value = apiGrouping, Save = saveGrouping } },
                { "composer", new ApiRow { Caption = label6,  Value = apiComposer, Save = saveComposer } },
                { "genre",    new ApiRow { Caption = label11, Value = apiGenre,    Save = saveGenre } },
                { "comment",  new ApiRow { Caption = label7,  Value = apiComment,  Save = saveComment } },
                { "year",     new ApiRow { Caption = label10, Value = apiYear,     Save = saveYear } },
            };

            toolStripStatusLabel.Text = "";

            try {
                _LoadConfig();
            } catch (Exception e) {
                toolStripStatusLabel.Text = e.Message;
            }
        }

        /// <summary>設定を読み込み、APIの名前と項目の見出しを画面に反映する</summary>
        private ApiConfig _LoadConfig() {
            var config = ApiConfig.Load(ApiConfig.DefaultPath);
            label9.Text = config.Name;
            foreach (var label in config.Labels) {
                (label.Key == "artwork" ? label8 : _rows[label.Key].Caption).Text = label.Value;
            }
            return config;
        }

        private void _ClearApiView() {
            foreach (var row in _rows.Values) {
                row.Value.Text = "";
                row.Save.Checked = false;
            }
            apiArtwork.Image = null;
            saveArtwork.Checked = false;
            _artworkFile = null;
        }

        /// <param name="buildQuery">検索語を作る関数</param>
        private void _SetApiView(Func<MetadataClient, string> buildQuery) {
            _ClearApiView();

            IDictionary<string, string> item;
            try {
                // 設定の変更がすぐ反映されるよう、毎回読み直す
                var config = _LoadConfig();
                var client = new MetadataClient(config);
                var query = buildQuery(client);
                item = client.Find(query);
                if (item == null) {
                    toolStripStatusLabel.Text = query + " は " + config.Name + " で見つかりませんでした。";
                    return;
                }
            } catch (Exception e) {
                toolStripStatusLabel.Text = e.GetBaseException().Message;
                return;
            }

            foreach (var row in _rows) {
                row.Value.Value.Text = item[row.Key];
                row.Value.Save.Checked = item[row.Key] != "";
            }
            toolStripStatusLabel.Text = "取得成功";
            _SetApiArtwork(item["artwork"]);
        }

        private void _SetApiArtwork(string url) {
            if (url == "") {
                return;
            }
            try {
                var uri = new Uri(url);
                if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) {
                    throw new NotSupportedException("http(s) 以外のURLです: " + url);
                }
                var file = Path.Combine(Application.StartupPath, "apitmp.jpg");
                using (var wc = new System.Net.WebClient()) {
                    wc.DownloadFile(uri, file);
                }
                _artworkFile = file;
                apiArtwork.ImageLocation = file;
                saveArtwork.Checked = true;
            } catch (Exception e) {
                Console.WriteLine(e.Message);
                toolStripStatusLabel.Text = "アートワーク取得エラー";
            }
        }

        private void _FetchForTrack() {
            _SetApiView(client => client.BuildQuery(_Track.Name, _Track.Artist, _Track.Album));
        }

        private void _SetiTunesLibraryView(IITTrack iTrack) {
            iTunesTitle.Text = iTrack.Name;
            iTunesArtist.Text = iTrack.Artist;
            iTunesAlbum.Text = iTrack.Album;
            iTunesGrouping.Text = iTrack.Grouping;
            iTunesComposer.Text = iTrack.Composer;
            iTunesComment.Text = iTrack.Comment;
            iTunesGenre.Text = iTrack.Genre;
            if (iTrack.Year != 0) {
                iTunesYear.Text = iTrack.Year.ToString();
            } else {
                iTunesYear.Text = null;
            }

            var awc = from IITArtwork aw in iTrack.Artwork
                      select aw;

            // 動画の場合、デフォルト画像として1stフレームが登録済み。
            // 追加した画像との判定が難しいので出演者名の登録有無で判定できることにする
            if (0 == awc.Count() || iTrack.Artist == null) {
                iTunesArtwork.Image = null;
                return;
            }
            var faw = awc.First();
            try {
                var tmpFileName = Application.StartupPath + @"\iTunestmp.jpg";
                faw.SaveArtworkToFile(tmpFileName);
                iTunesArtwork.ImageLocation = tmpFileName;
            } catch (Exception e) {
                Console.WriteLine(e.Message);
                toolStripStatusLabel.Text = "iTunesライブラリ ジェケット表示エラー";
            }
        }

        IITTrack _Track = null;
        private void toolStripButton1_Click(object sender, EventArgs e) {
            if (_Track == null) {
                return;
            }

            try {
                _iTunes.Stop();
                if (saveTitle.Checked)
                    _Track.Name = apiTitle.Text;
                if (saveArtist.Checked)
                    _Track.Artist = apiArtist.Text;
                if (saveAlbum.Checked)
                    _Track.Album = apiAlbum.Text;
                if (saveGrouping.Checked)
                    _Track.Grouping = apiGrouping.Text;
                if (saveComposer.Checked)
                    _Track.Composer = apiComposer.Text;
                if (saveComment.Checked)
                    _Track.Comment = apiComment.Text;
                if (saveGenre.Checked)
                    _Track.Genre = apiGenre.Text;
                if (saveYear.Checked)
                    _Track.Year = int.Parse(apiYear.Text);
                if (saveArtwork.Checked)
                    _Track.AddArtworkFromFile(_artworkFile);
            } catch (Exception ex) {
                toolStripStatusLabel.Text = ex.Message;
                return;
            }

            toolStripStatusLabel.Text = "iTunesライブラリ更新完了";
            _SetiTunesLibraryView(_Track);
        }

        private void 情報を取得Button_Click(object sender, EventArgs e) {
            if (_Track != null) {
                _FetchForTrack();
            }
        }

        private void 前へ_Click(object sender, EventArgs e) {
            _iTunes.PreviousTrack();
        }

        private void 次へPToolStripMenuItem_Click(object sender, EventArgs e) {
            _iTunes.NextTrack();
        }

        private void 次へ_Click(object sender, EventArgs e) {
            _iTunes.NextTrack();
        }

        private void 前へPToolStripMenuItem_Click(object sender, EventArgs e) {
            _iTunes.PreviousTrack();
        }

        private void 検索Button_Click(object sender, EventArgs e) {
            _SetApiView(_ => 検索語TextBox.Text);
        }

        private void 停止toolStripButton_Click(object sender, EventArgs e) {
            _iTunes.Stop();
        }

        private void toolStripCurrentTrackUpdateButton_Click(object sender, EventArgs e) {
            _Track = _iTunes.CurrentTrack;
            if (_Track == null) {
                toolStripStatusLabel.Text = "再生中のトラックがありません。";
                return;
            }
            _SetiTunesLibraryView(_Track);
            toolStripStatusLabel.Text = "";
            if (再生と同時に取得DToolStripMenuItem.Checked) {
                _FetchForTrack();
            }
        }
    }
}

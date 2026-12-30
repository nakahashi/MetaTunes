# MetaTunes

APIから取得した情報で、iTunesのトラックのメタデータを更新するWindowsアプリです。
どのAPIをどう呼び、レスポンスのどの値をiTunesのどの項目に入れるかは、JSONの設定ファイルで決めます。

## 必要なもの

- Windows版 iTunes
- .NET Framework 4.8
- ビルドする場合は Visual Studio 2022 または 2026

## 使い方

1. 設定ファイルを用意します(下記)。
2. iTunesでトラックを再生し、「現在のトラック更新」を押します。トラックの情報が左に、APIから取得した情報が右に表示されます。
3. 反映したい項目にチェックを入れて「保存」を押します。

検索語を自分で入力して「検索」を押すこともできます。

## 設定ファイル

次の順に探します。

1. 環境変数 `METATUNES_CONFIG` に書いたパス
2. `%APPDATA%\MetaTunes\config.json`

[config.example.json](config.example.json) は、APIキーのいらない iTunes Search API を使う例です。コピーして書き換えてください。
設定は取得のたびに読み直すので、書き換えてもアプリの再起動は不要です。

| キー | 内容 |
|---|---|
| `name` | 画面に表示するAPIの名前 |
| `query` | トラックから検索語を作る式。`${title}` `${artist}` `${album}` が使えます。省略すると `${title} ${artist}` |
| `labels` | 画面の見出しの変更。例: `{ "artist": "出演" }` |
| `url` | 呼び出すURL(GETのみ) |
| `params` | URLに付けるパラメータ。値は自動でエンコードされます |
| `headers` | リクエストヘッダー |
| `result` | レスポンスのうち、1件分の情報がある位置 |
| `fields` | iTunesの項目と、`result` から見た値の位置の対応 |
| `requests` | 複数の呼び出し方を順に試すときに使います(下記) |

### 変数

`url` `params` `headers` では次の変数が使えます。

- `${query}`: 検索語
- `${env:名前}`: 環境変数。APIキーを設定ファイルに書きたくないときに使います

### fields

使える項目は `title` `artist` `album` `grouping` `composer` `genre` `comment` `year` `artwork` です。
`year` は値から最初の4桁の数字を取り出します。`artwork` は画像のURLを指定します。

値は、位置を表す文字列か、次のオブジェクトで指定します。

| キー | 内容 |
|---|---|
| `path` | 値の位置。例: `info.actors[0].name`、`info.actors[*].name` |
| `value` | 固定の文字列。`path` の代わりに使います |
| `where` | `path` で見つかった要素を型で絞り込みます。例: `{ "id": "number" }` |
| `select` | 絞り込んだ要素の中での値の位置 |
| `separator` | 値が複数あるときの区切り。省略すると半角スペース |
| `replace` | 文字列の置き換え。例: `{ "small.jpg": "large.jpg" }` |

### requests

上から順に呼び出し、最初に見つかった結果を使います。
共通の内容はトップレベルに書き、違う部分だけを各要素に書きます。

```json
{
  "url": "https://api.example.com/search",
  "params": { "key": "${env:EXAMPLE_API_KEY}", "q": "${query}" },
  "result": "items[0]",
  "fields": { "title": "title" },
  "requests": [
    { "params": { "category": "movie" } },
    { "params": { "category": "music" }, "fields": { "genre": { "value": "音楽" } } }
  ]
}
```

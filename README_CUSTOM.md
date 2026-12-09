# FaceEmo Custom

[FaceEmo](https://github.com/suzuryg/face-emo)（suzuryg 氏作、MIT ライセンス）を私用に改修したフォークです。
公式のパッケージではありません。不具合を本家に報告しないでください。

| 項目 | 値 |
| --- | --- |
| パッケージID | `jp.terufuji3.face-emo-custom` |
| 表示名 | FaceEmo Custom |
| VCC に追加するURL | `https://terufuji3.github.io/face-emo-custom/index.json` |

公式の `jp.suzuryg.face-emo` とは同時に入れられません（中のスクリプトが同じ名前のため）。入れ替えて使います。
シーンに保存されるデータの形は本家と同じなので、入れ替えても表情セットはそのまま読めます。

## 本家との違い

1つの表情セット（FaceEmo オブジェクト）を、複数のアバターで安全に使い回すための変更です。

- インスペクターに「登録アバター」の一覧があります。ここに並べたアバター全員に、適用のとき同じ表情メニューが入ります。
- 編集画面は、一覧の各行にある「このアバターで開く」から開きます（上部の大きな起動ボタンはなくなりました）。
- 1体のアバターを登録できる表情セットは1つだけです。ほかに登録済みのアバターを追加しようとすると、「移す」「やめる」を選ぶ確認が出ます。
- 登録が重なっているあいだは、編集画面を開けません。インスペクターの一覧で、重なっている行に相手の名前が出ます。
- ヒエラルキーの FaceEmo アイコンは、登録先の表情セットを開きます。未登録のアバターでは、勝手に新しく作らず、先に確認します。
  アバターの中に既存の表情セットのメニューが入っている場合（アバターを複製した場合など）は、その表情セットへの登録を提案します。
- 編集画面のプレビューは、開いたアバターで表示されます（開いたアバターが一覧の先頭に入れ替わります）。

## ブランチ

- `main` … 本家の `main` をそのまま追うためのブランチ。直接は変更しません。
- `custom` … 改修を入れたブランチ。リリースはここから作られます。

本家の更新を取り込むときは、`main` を本家に合わせてから `custom` に `main` をマージします。
改修で触った本家のファイルは次の5つだけです。衝突するとしたらここです。

- `Packages/jp.suzuryg.face-emo/package.json`
- `Packages/jp.suzuryg.face-emo/Editor/Detail/DetailConstants.cs`
- `Packages/jp.suzuryg.face-emo/Editor/Detail/PackageVersionChecker.cs`
- `Packages/jp.suzuryg.face-emo/Editor/Detail/View/InspectorView.cs`
- `Packages/jp.suzuryg.face-emo/Editor/AppMain/FaceEmoLauncher.cs`

追加したファイルは `Editor/Detail/Custom/` と `Editor/AppMain/FaceEmoLauncher.Custom.cs`、`.github/workflows/custom-release.yml` です。

## リリースの出し方

1. `Packages/jp.suzuryg.face-emo/package.json` の `version` を上げる
2. `custom` ブランチに push する
3. GitHub Actions の「Custom Release」が、zip の作成、リリースの作成、VCC 用の一覧の更新まで行う

バージョンは `1.7.1001` のように付けます。3つ目の数字が「(本家の3つ目の数字 + 1) × 1000 + このフォークでの連番」です（本家 1.7.0 の1回目 = 1.7.1001）。ハイフン付きの形にすると VCC でプレリリース版の扱いになるので使いません。

一度出したバージョンは上書きも削除もしません。直したいときは、必ずバージョンを上げます。

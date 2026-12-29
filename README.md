# PDF・TIFF入稿点検工房 (無料版)

印刷入稿前のPDFと多ページTIFFを、読み取り専用で点検するWindowsツールです。
元ファイルは一切変更しません。指摘はページ番号付きの日本語レポート(○/△/×と直し方)で表示します。

## 点検内容

- ページサイズ混在(PDF/TIFF)
- 塗り足し不足(PDFのTrimBox/MediaBoxから推定、基準3mm)
- 解像度不足(PDF内画像の実効dpi、TIFFのdpi。基準300dpi)
- RGB混入(DeviceRGB / RGBカラーTIFF)
- フォント未埋め込みの疑い(PDF)
- 白紙/黒ページの疑い
- 暗号化(パスワード保護)PDF

## 無料版と有料版

- 無料版(本リポジトリ、GPL-3.0): 単一ファイルの点検と画面レポート、名前付きプリセット(点検基準の保存・切り替え)
- 有料版(BOOTHで販売): フォルダ一括点検、レポートPDF/CSV出力、TIFF詳細点検(ICCプロファイル・圧縮・アルファ等)

## 動作環境

- Windows 10/11 (64bit)
- .NET 10 Desktop Runtime (x64)

## 使い方

1. アプリを起動し、PDFまたはTIFFファイルをドラッグ&ドロップ(または「ファイル選択」)
2. 「点検する」でレポート表示。行を選ぶと直し方が出ます
3. 点検基準(塗り足し・最低解像度・RGB混入の扱い・想定ページサイズ)は、印刷所ごとの名前付きプリセットとして保存・読み込みできます。「初期値に戻す」で標準基準へ戻せます(保存済みプリセットは消えません)。保存先は `%LocalAppData%\PdfTiffNyukoTenkenKoubou\presets.json` です

## 注意事項

- 点検は目安です。入稿可否を保証するものではありません。最終確認は入稿先の仕様で行ってください。
- 圧縮されたPDF内部構造など、確認できない項目は△(要確認)として表示します。
- BigTIFFは未対応です。

## 開発

- VB.NET / .NET 10 LTS / WinForms、ロジック(Core)とUIを分離
- PDF読み取り: PdfPig 0.1.16(Apache-2.0、商用可。THIRD_PARTY_NOTICES.md参照)
- TIFF解析: 自前実装
- 自動検証: `--selftest [出力フォルダ]`(テスト用PDF/TIFFを生成して点検結果と元ファイル不変更を検証)
- インストーラー: `Installer/build.ps1` で publish+selftest 後、Inno Setup で `Installer/PdfTiffNyukoTenkenKoubou.iss` をコンパイル

## ライセンス

GPL-3.0(LICENSE参照)。PdfPigはApache-2.0です(THIRD_PARTY_NOTICES.md参照)。

## 有料版（BOOTH）

- 有料版: https://booth.pm/ja/items/9414652?utm_source=github&utm_medium=readme&utm_campaign=pdftiff

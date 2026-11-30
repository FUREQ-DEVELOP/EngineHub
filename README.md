# EngineHub

GameEngineおよびEngineEditorの利用環境を管理するソフトウェアです。

## 開発目標

- ゲームプロジェクトの作成と管理
- エンジンバージョンの管理
- SDKおよびエディターのインストール
- プロジェクト単位のバージョン固定
- モジュールの導入と管理
- エディターの起動

## 責務

エンジン利用者の制作環境を管理します。

Organization全体の共同開発管理ポータルとは別の製品です。

## 管理担当

Engine-Team

## 開発状況

`src/Aeris.Packages` にプロジェクト単位のパッケージ導入処理を実装中です。ATMERA の Bloom と Module Framework、および Aeris 用プラグインのリリース ZIP を GitHub CLI で取得し、ZIP・ファイル単位の SHA-256、マニフェスト、ライセンスを検証して `Packages/` 以下に導入します。ATMERA の基本描画機能は Aeris Editor の初期構成に含め、追加パッケージとして扱いません。Aeris 用プラグインのリリースと実行時ロードは今後のフェーズです。

## ライセンス

未決定。

## 利用方法

- 作業は `main` からブランチを作成し、Pull Requestで提案してください。
- タスクはGitHub Issues / Projectsで管理します。
- 変更の責務: EngineHub。担当Team: `Engine-Team`。
- 依存関係や開発状況は [DevelopmentDocs](https://github.com/FUREQ-DEVELOP/DevelopmentDocs) を参照してください。

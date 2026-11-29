<div align="center">

<img src="Docs/images/banner.jpg" alt="LAST LIGHT" width="100%">

<h1>LAST LIGHT</h1>

<p><b>暗い研究施設で目を覚ました。<br>
懐中電灯の電池が切れる前に、非常口のカードキーを見つけて、ここから出ろ。</b></p>

<p>
<img src="https://img.shields.io/badge/Unity-6.3_LTS-000000?style=for-the-badge&logo=unity&logoColor=white" alt="Unity 6.3 LTS">
<img src="https://img.shields.io/badge/URP-DirectX_12-4B8BBE?style=for-the-badge" alt="URP">
<img src="https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white" alt="C#">
<img src="https://img.shields.io/badge/Windows-0078D6?style=for-the-badge&logo=windows&logoColor=white" alt="Windows">
</p>

<p>
<a href="#ゲームについて">ゲームについて</a> ・
<a href="#遊び方">遊び方</a> ・
<a href="#操作">操作</a> ・
<a href="#開発について">開発について</a> ・
<a href="#クレジット">クレジット</a>
</p>

</div>

<br>

## ゲームについて

<table>
<tr><td><b>タイトル</b></td><td>LAST LIGHT</td></tr>
<tr><td><b>ジャンル</b></td><td>一人称 3D ホラー・脱出</td></tr>
<tr><td><b>プレイ人数</b></td><td>1人</td></tr>
<tr><td><b>操作</b></td><td>キーボード＋マウス</td></tr>
<tr><td><b>制作</b></td><td>Konnno-souta（1人で制作）</td></tr>
</table>

<img src="Docs/images/gallery.jpg" alt="スクリーンショット" width="100%">

### ゲームの特徴

<img src="Docs/images/features.png" alt="ゲームの特徴" width="100%">

<br>

## 遊び方

<img src="Docs/images/flow.png" alt="ゲームの流れ" width="100%">

### 目的
スタート地点のうしろにある **EXIT の扉** を、**非常口のカードキー** で開けて脱出します。

| | やること |
|:---:|---|
| **1** | 倒れた所から目を覚まし、起き上がるとスタート |
| **2** | 懐中電灯で照らしながら、本館でカードキーと電池を集める |
| **3** | 扉のわきのカードリーダーと、同じ色のカードキーで扉を開ける |
| **4** | くずれた天井や通気口は、しゃがんでくぐって別館へ |
| **5** | 施設の奥に隠された、非常口のカードキーを見つける |
| **6** | EXIT の扉を開けて脱出。クリアタイムが出て、エンドロールへ |

> [!WARNING]
> **ゲームオーバーになる時**
> - 見回っている「あれ」に捕まる
> - 懐中電灯の電池が切れる

### カードキー

<img src="Docs/images/keycards.png" alt="カードキー" width="100%">

赤・青・黄・オレンジ・紫のカードキーは、**同じ色の枠のカードリーダー** が付いた扉を開けます。  
緑の **非常口のカードキー** は、スタート地点の EXIT の扉を開けます。

<br>

## 操作

<img src="Docs/images/controls.jpg" alt="操作説明" width="100%">

<details>
<summary><b>キーの一覧を見る</b></summary>
<br>

| | キー | 動き |
|---|---|---|
| **移動** | <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> | 歩く |
| | <kbd>Shift</kbd> + <kbd>W</kbd> | 走る（スタミナを使う） |
| | マウス | 見回す |
| **しゃがむ** | <kbd>C</kbd> | しゃがむ / 立つ |
| | <kbd>Ctrl</kbd> | 押している間しゃがむ |
| | <kbd>Space</kbd> | 立ち上がる |
| **探索** | <kbd>E</kbd> | 調べる・拾う・扉を開ける |
| | <kbd>F</kbd> | 懐中電灯をつける / 消す |
| | <kbd>Tab</kbd> | 持ち物を開く / 閉じる |
| **持ち物** | <kbd>↑</kbd> <kbd>↓</kbd> | 選ぶ |
| | <kbd>Enter</kbd> / 左クリック | 使う |
| **演出** | <kbd>Esc</kbd> | オープニング・エンドロールを飛ばす |

</details>

<br>

## 開発について

### 開発環境

| 項目 | 内容 |
|---|---|
| エンジン | Unity 6.3 LTS（6000.3.9f1） |
| 描画 | Universal Render Pipeline（URP）/ DirectX 12 |
| 言語 | C# |
| 担当 | 企画・ゲームデザイン・プログラム・マップ・サウンド調整（すべて1人） |

### 動かし方

```text
1. このリポジトリをクローンする
2. Unity Hub で、Unity 6.3 LTS を使ってプロジェクトを開く
3. Assets/Scenes/Titlle.unity を開いて、再生する
```

シーンは **Titlle（タイトル）→ MainScene（ゲーム）→ EndCredits（エンドロール）** の順につながっています。

### 工夫したところ

<table>
<tr>
<td width="50%" valign="top">

**🗺️ マップを作るツール**<br>
本館と別館は、メニュー1つで組み立て直せるエディター拡張で作りました。キットの部品を手で並べると、壁や床がずれてしまうためです。

</td>
<td width="50%" valign="top">

**🧎 しゃがみを、ゲームの道に**<br>
すき間の高さと幅は、プレイヤーの体の大きさから計算して決めました。「あれ」はしゃがめないので、しゃがんで入る場所は少しだけ安全です。

</td>
</tr>
<tr>
<td valign="top">

**👁️ 「あれ」の動き**<br>
NavMesh で施設を巡回し、見つけると追いかけます。スタート地点の扉を開けるまでは動かないので、最初は落ち着いて操作を覚えられます。

</td>
<td valign="top">

**⚡ 重さの対策**<br>
遠くのライトを止める仕組みを入れ、カメラと霧の設定を見直して、部屋が途中で消える問題を直しました。

</td>
</tr>
</table>

<details>
<summary><b>フォルダ構成を見る</b></summary>
<br>

```text
Assets/
├─ Scenes/         タイトル・ゲーム・エンドロール
├─ Script/
│  ├─ Player/      移動・しゃがみ・カメラ・持ち物・「あれ」の AI
│  ├─ Door/        カードキーで開く扉
│  ├─ Exit/        脱出の扉・非常口のカードキー
│  ├─ Ending/      脱出の演出・エンドロール
│  ├─ Intro/       目覚めのオープニング
│  ├─ Enemy/       巡回ルート・扉が開くまで止める仕組み
│  ├─ Title/       タイトル画面・ロード画面
│  ├─ Light/       ライトの軽量化・暗さの調整
│  ├─ SceneTools/  本館と別館を作るツール・小物を置くツール
│  └─ Video/       プレイ動画の録画
├─ Sound/          効果音の管理（SEManager / SEBank）
└─ Prefab/ Model/ Material/ Font/ …
```

</details>

<details>
<summary><b>エディター拡張（Tools メニュー）を見る</b></summary>
<br>

| メニュー | できること |
|---|---|
| `Tools/Scene` | 本館と別館を組み立てる / 元に戻す |
| `Tools/Enemy` | 巡回ルートを作り直す・「あれ」を置く・扉が開くまで止める |
| `Tools/Key` | カードキーを作る・置く・扉をカードキーの扉にする |
| `Tools/Exit` | 非常口のカードキー・脱出の扉・エンドロールのシーンを作る |
| `Tools/Intro` | 目覚めの演出を置く |
| `Tools/Props` | アセットストアの小物を、部屋のテーマに合わせて置く |
| `Tools/Light` | 暗さをスライダーで調整する |
| `Tools/Start` | 操作説明のポスターを壁に貼る |
| `Tools/SE` | 効果音の登録と音量の調整 |
| `Tools/Video` | ゲーム画面を MP4 で録画する |

</details>

<br>

## クレジット

**制作**：Konnno-souta

<details>
<summary><b>使わせていただいた素材を見る</b></summary>
<br>

**3D モデル・アセット**（Unity Asset Store ほか）
- SciFi Warehouse Kit
- Shadowlop
- Free Sci-Fi Office Pack — Terresquall
- PBR - Hospital Horror Pack. Free — DNK_DEV
- SpaceSkies Free
- Flashlight / Horror Puzzle Items / Gabies Assets / Loafbrr Assets / kΩsmaragd / Nature Starter Kit 2 / Sci-fi assets

**フォント**
- 07鉄瓶ゴシック
- 源暎ラテゴ / 源暎ラテミン / 源暎モノコード
- IPAex明朝
- ふぉんとうは怖い明朝体
- onryou
- x12y20pxScanLine / x14y20pxScoreDozer

**音楽**
- eternal darkness — Maniira（DOVA-SYNDROME）
- Ambient Horror Track 01 — Music by Cleyton Kauffman（CC0）
- Paranoid Truth — OpenGameArt.org

**効果音**
- Kenney — Interface Sounds / UI Audio / Sci-Fi Sounds / Impact Sounds / RPG Audio
- OpenGameArt.org — Door Open Door Close Set / old elevator door / breathing tired / Monster snarls / silent beast growls / Evil creature / Monster Sound Pack / Game Over IV / String and piano horror stings
- Freesound.org — 心臓の音

素材の権利は、それぞれの作者に帰属します。素材だけを取り出して、再配布しないでください。

</details>

<br>

<div align="center">

<img src="Docs/images/divider.png" alt="" width="60%">

**Thanks for playing.**

</div>

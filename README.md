# SnS Long Reach (SnsLongReach) 1.0.0

Makes Sword & Shield attack hitboxes bigger: by default about twice the reach and twice the thickness (each can be set from 0.25 to 5 times). Damage and other attack values and save data are not changed.

## What it does

- While you hold Sword & Shield, the mod makes your attack hitboxes bigger. By default they reach about twice as far and are twice as thick (each can be set from 0.25 to 5 times).
- Only the shape of the attack hitboxes is changed. Damage, element, part breaks and other attack values are not changed.
- No game file and no save data is changed. When you close the game, nothing stays changed.

## Requirements

- Monster Hunter: World: Iceborne (PC / Steam), game version 15.23 (build 421810).
- SharpPluginLoader 2.0.0 (https://github.com/Fexty12573/SharpPluginLoader) and the .NET 8 runtime. With another version of SharpPluginLoader some features may switch themselves off.

## Installation

1. Install SharpPluginLoader 2.0.0 first.
2. Extract the zip into the game folder (the folder that contains `MonsterHunterWorld.exe`), so that `nativePC\plugins\CSharp\SnsLongReach\SnsLongReach.dll` exists.
3. The config file `nativePC\plugins\CSharp\SnsLongReach\SnsLongReach.json` is created on the first start. Edit it while the game is closed.

## Usage

No key is needed: install the mod and it works.

## Settings

| Setting | Default | Description |
|---|---|---|
| `Name` | `"SnsLongReach"` | Config name used by SharpPluginLoader. Do not change. |
| `Version` | `"1"` | SharpPluginLoader's config-format field, not the mod version. Leave it as it is. |
| `Enabled` | `true` | `false`: the hitboxes are not changed; hitboxes already changed are set back. |
| `Scale` | `2.0` | Reach multiplier for attack hitboxes. `2.0` = about twice as far. The size of box-shaped hitboxes is multiplied too. Allowed `0.25` to `5`. |
| `RadiusScale` | `2.0` | Thickness multiplier: multiplies the radius of sphere and capsule attack hitboxes. Allowed `0.25` to `5`. |
| `Files` | `["wp01"]` | Hitbox files whose attack hitboxes are changed: a file counts when its path contains one of these texts (case does not matter). `"wp01"` = Sword & Shield. |
| `OnlySwordAndShield` | `true` | Only while your equipped weapon is Sword & Shield; otherwise the hitboxes are set back. |
| `ScanSeconds` | `0.5` | Seconds between checks of the loaded hitbox data. Allowed `0.1` to `10`. |
| `WriteLog` | `false` | `true` writes the mod's own log file to the `logs` folder next to the DLL. With `false`, no log file or folder is created. |
| `LogActiveHitboxes` | `false` | With `WriteLog` on: also logs the size of each of your hitboxes when the game turns it on. |
| `SoloOnly` | `false` | `true`: the hitboxes are only changed while no other hunter is in the same stage as you and nobody else is in your quest; otherwise they are set back. `false`: they stay changed in multiplayer too. |

## Multiplayer

- By default the mod also works in multiplayer. A hit is decided on the PC of the player who attacks, so you really do get more hits. You also hit, trip and flinch your allies more often. To use the mod only when you play alone, set `SoloOnly` to `true`.
- The hitbox data is shared by every Sword & Shield hunter in your game. While your hitboxes are bigger, the hitboxes of other Sword & Shield hunters are also bigger on your screen. Their hits are decided on their own PCs.

## Known issues

- A large `Scale` also moves hitboxes that sit away from the blade further out. Very large values may put hitboxes in odd places.

## Works well with

- SnsNoMount (your Sword & Shield attacks no longer build up mount): it changes other values in the same hitbox data, so the two mods can be used together.
- The author's other Sword & Shield mods (SnsQuickGuard, SnsClawInstant, SnsBurstFirst) can also be used together with this mod, and their default keys do not overlap.

## Uninstallation

Close the game and delete the folder `nativePC\plugins\CSharp\SnsLongReach`.

## Disclaimer

- This is an unofficial mod. It is not affiliated with Capcom or Nexus Mods. Monster Hunter is a trademark of Capcom Co., Ltd.
- The mod reads and writes values in the game's memory while the game runs. Back up your save data and use it at your own risk.
- The software is provided "as is", without warranty of any kind (see `LICENSE`). The author is not responsible for any damage resulting from its use.

## Credits

- SharpPluginLoader by Fexty (MIT License): https://github.com/Fexty12573/SharpPluginLoader
- The layout of the hitbox data was taken from SharpPluginLoader's source code (MIT License).

## Building from source

1. Install the .NET 8 SDK.
2. Copy `SharpPluginLoader.Core.dll` from `<game>\nativePC\plugins\CSharp\Loader\` into a folder named `ref` next to `SnsLongReach.csproj` (or pass the folder with `-p:SplRefDir=<folder>/`).
3. Run `dotnet build -c Release`. The plugin is written to `bin\Release\net8.0\SnsLongReach.dll`.

## License

MIT License, Copyright (c) 2026 LoneWolfYamamoto. See `LICENSE` (`LICENSE.txt` in the zip).

Source: https://github.com/LoneWolfYamamoto/SnsLongReach

## 日本語

**片手剣の攻撃判定を広げる**

片手剣の攻撃判定を、初期値でリーチ約 2 倍、太さ 2 倍に広げます（どちらも 0.25〜5 倍で変更可）。ダメージなどの値とセーブデータは変えません。

### 概要

- 片手剣を持っている間、自分の攻撃判定を大きくします。初期値ではリーチが約 2 倍、太さが 2 倍になります（どちらも 0.25〜5 倍で変更可）。
- 変えるのは攻撃判定の形だけです。ダメージ、属性、部位破壊などの値は変えません。
- ゲームのファイルとセーブデータは変えません。ゲームを閉じれば元に戻ります。

### 使い方

- 導入するだけで動きます。キー操作はありません。

### 主な設定

- `Scale`（初期値 `2.0`）：リーチの倍率です。`2.0` で約 2 倍先まで届きます。箱の形の判定は、大きさもこの倍率で変わります。0.25〜5 の範囲で指定します。
- `RadiusScale`（初期値 `2.0`）：球とカプセルの形の判定の太さの倍率です。0.25〜5 の範囲で指定します。
- `SoloOnly`（初期値 `false`）：`true` にすると、同じ場所にほかのハンターがおらず、クエストに自分以外の参加者がいないときだけ判定を大きくします。
- `Enabled`（初期値 `true`）：`false` にすると、判定を変えません。

全設定は上の英語の Settings の表にあります。

### マルチプレイ

- 初期設定ではマルチプレイでも働きます。当たりは攻撃した人の PC で決まるので、ヒット数が実際に増えます。味方に当てて転ばせたりひるませたりすることも増えます。ソロだけで使いたいときは `SoloOnly` を `true` にします。
- 判定データは自分のゲーム内の片手剣ハンター全員で共有されるため、判定を大きくしている間は、自分の画面ではほかの片手剣ハンターの判定も大きくなります。ほかの人の当たりは、その人の PC で決まります。

### 注意点

- `Scale` を大きくすると、刃から離れた判定もさらに外へ動きます。とても大きな値では、おかしな位置に判定が出ることがあります。

### おすすめの組み合わせ

- SnsNoMount（片手剣の攻撃で乗り蓄積が入らなくなる MOD）：同じ判定データの別の値を変えるので、同時に使えます。
- 同じ作者のほかの片手剣の MOD（SnsQuickGuard、SnsClawInstant、SnsBurstFirst）とも一緒に使えます。初期キーも重なりません。

### クレジット

- SharpPluginLoader（Fexty、MIT License）：https://github.com/Fexty12573/SharpPluginLoader
- 判定データの構造は、SharpPluginLoader のソース（MIT License）から取りました。

### 必要なもの

- Monster Hunter: World: Iceborne（PC / Steam）ver. 15.23（build 421810）
- SharpPluginLoader 2.0.0（https://github.com/Fexty12573/SharpPluginLoader）と .NET 8 ランタイム。ほかの版では一部の機能が止まることがあります。

### 導入

- SharpPluginLoader 2.0.0 を先に導入します。
- zip をゲームフォルダ（`MonsterHunterWorld.exe` のある場所）に展開し、`nativePC\plugins\CSharp\SnsLongReach\SnsLongReach.dll` の位置に置かれるようにします。
- 設定ファイル `nativePC\plugins\CSharp\SnsLongReach\SnsLongReach.json` は初回起動時に作られます。編集はゲームを閉じてから行ってください。

### 削除

- ゲームを閉じて `nativePC\plugins\CSharp\SnsLongReach` フォルダを削除します。

### 注意

- 非公式の MOD です。Capcom および Nexus Mods とは関係ありません。Monster Hunter は株式会社カプコンの商標です。
- ゲームの実行中にメモリ上の値を読み書きします。セーブデータのバックアップを取り、自己責任でお使いください。
- 無保証です。使用によって生じた損害について、作者は責任を負いません。

### ライセンス

- MIT License（Copyright (c) 2026 LoneWolfYamamoto）。ソース：https://github.com/LoneWolfYamamoto/SnsLongReach

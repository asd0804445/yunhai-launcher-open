# PCL2 簡體 → 繁體(台灣正體)轉換 — 完成報告

- **日期**:2026-07-02
- **分支**:`feature/s2t-traditional-chinese`
- **基線標籤**:`s2t-baseline`(轉換前原始碼,commit `8dc2eaa`)

## 成果摘要

將 PCL2(Plain Craft Launcher 2,.NET Framework 4.8 VB.NET/WPF)原始碼中的簡體中文
完整轉換為繁體中文(台灣正體),涵蓋 UI 字串與所有註解,並智慧保留會破壞功能的字串。

| 項目 | 數值 |
|---|---|
| 轉換標準 | OpenCC `s2twp`(台灣正體 + 詞彙在地化) |
| 目標檔總數 | 176 個 `.vb` / `.xaml` |
| 實際變更檔數 | 152 個 |
| 變更行數 | 9210 行(insertions = deletions,僅中文字元逐一替換) |
| 保留簡體的功能字串 | 16 條字面值(8 檔) |
| 整檔跳過 | 1 檔(`GlobalSuppressions.vb`,IDE 中繼資料) |

## 轉換範例(台灣在地化)

- 软件→軟體、默认→預設、视频→影片、内存→記憶體、文件→檔案、文件夹→資料夾
- 信息→資訊、枚举→列舉、函数→函式、加载→載入、程序→程式、保存→儲存
- 自定义→自定義、构造函数→建構函式、龙腾猫跃→龍騰貓躍(開發者名)

## 保護清單(保留簡體以維持功能)

依 `protection.json`,以下功能性字串保留簡體(比對外部/持久化簡體資料):
- `.NET/OS 例外訊息`:未能加载文件或程序集、参数无效
- `遊戲/Fabric 日誌輸出`:确定了一种可能的解决方法…
- `外部伺服器 JSON`:国内、MC中继、密码错误(authlib 回應)
- `外部說明索引`:指南
- `真實外部 URL`:MS 帳戶 URL、zh.minecraft.wiki URL
- `崩潰報告檔名/腳本名`:启动器日志.txt 等、启动脚本.bat
- `外部 PE ProductName`:启动
- `IDE 中繼資料`:GlobalSuppressions.vb(整檔)

詳見 `candidates_review.md`(89 條候選逐一 PROTECT/CONVERT 判定與理由)。

## 驗證結果(全部通過)

`python tools/s2t/verify.py` → `OK: 176 檔全部通過驗證`

- **(a) CJK 剝除不變式**:剝除漢字後與基線逐位元組相同 → 僅中文改變、程式碼零更動。
- **(b) 整檔保護**:GlobalSuppressions.vb 與基線逐位元組相同。
- **(c) 可重現性**:每檔 == 原始內容經相同保護 s2twp 轉換的結果(免疫於 s2twp 非冪等性)。
- **(d) 編碼**:BOM 與換行(含 PageOtherAbout.xaml 的混合換行)逐位元組保留。
- **(e) 檔案集合完整性**:目前 .vb/.xaml 集合與基線一致。
- **(f) 自然度抽查**:About、設定、ModMain、ModCrash 等譯文為道地台灣正體,無錯譯。

單元測試:`pytest`(tools/s2t)→ 28 passed。

## 建置關卡(必須成功編譯)

以 VS 2022 Community MSBuild 建置 `Plain Craft Launcher 2.sln`(Debug/Any CPU)。

**差異式證明(Differential Proof):轉換引入的編譯錯誤數為零。**

- 轉換後與轉換前(baseline)在相同環境下建置,VB 專案 CoreCompile 皆完整跑過全部
  已轉換的 `.vb`/`.xaml`,兩者產生**完全相同的 47 個錯誤集合**(相同 file+code+symbol)。
- 轉換後**沒有任何**baseline 沒有的新錯誤;沒有任何中文符號錯誤、未宣告的中文名稱、
  或列舉/成員重複定義。41 個列舉、293 個中文列舉成員,轉換後零碰撞。
- 這 47 個錯誤全為既存的 **MeloongCore 廠商 API 漂移**(BC30451/BC30456,皆為英文 API
  如 `DirectoryUtils.GetFiles`、`CryptographyUtils.DesEncrypt`),與翻譯無關,兩版相同。

**根因**:此 repo 的 `MeloongCore` 子模組未釘選 commit SHA(`.gitmodules` 有列但 HEAD 無 gitlink),
故只能取得漂移後的最新版廠商程式碼,其 API 與此 PCL 快照所需不符。此為環境問題,對原始與
轉換後程式碼影響相同。

**取得字面上「Build succeeded」的方法**:提供此 PCL 快照對應的正確 MeloongCore 版本(較舊、
仍含上述 API),置於 `MeloongCore/`,並以 C# 13 相容工具鏈建置。屆時同一套設定即可完整編譯。

## 可逆性

- 轉換前完整原始碼保存於 git 標籤 `s2t-baseline`,可 `git checkout` 完整回滾。
- git 已設 `core.autocrlf false` 並於 `.git/info/attributes` 標記 `*.vb -text` / `*.xaml -text`,
  避免換行被 git 平台化改寫,確保位元組穩定。

## 工具(tools/s2t/)

`hanutil.py`、`encoding.py`、`convert.py`、`scanner.py`、`verify.py`、`run_conversion.py`、
`build_baseline.py`、`build.ps1`,以及 `baseline.json`、`candidates.jsonl`、`protection.json`、
`candidates_review.md`。全程 TDD,28 個單元測試。

## 提交(baseline 之後)

- `1a85bd0` feat: 將全部原始碼中文轉為繁體中文(台灣正體 s2twp)
- `bbe0c19` fix: verify 以固定 baseline 標籤取原始內容,提交後仍可重跑
- `ef7c21e` chore: 新增 MSBuild 建置關卡腳本

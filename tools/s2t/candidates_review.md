# S2T 功能字串候選審核（Task 6）

轉換模型：轉換器會把每個 `.vb`/`.xaml` 中的中文字面量轉為繁體，**除非**列於 `protection.json`。
決策規則（雙向）：被比對的另一端若來自**我方原始碼字面量**（會一起被轉換）→ CONVERT；若來自**外部資料**（.NET/OS 例外訊息、伺服器 JSON、外部 PE/程序名、真實 URL slug、下載的說明索引）而維持簡體 → PROTECT。

保護語意假設：轉換器以「整個字串字面量等於保護值」為單位跳過（exact-literal）。因此保護 `"密码错误"` 只凍結剛好等於該值的字面量（行 831），不會誤凍結較長的顯示字串（行 849/855）。

統計：PROTECT = 24 個候選（其中 5 個 `样式` 由 whole_file 涵蓋）；CONVERT = 65 個候選。共 89。

| # | literal | file:line | decision | reason（另一端來源） |
|---|---------|-----------|----------|----------------------|
| 1 | 未能加载文件或程序集 | Application.xaml.vb:204 | PROTECT | 比對 `Detail.Contains` = .NET FileLoadException 執行期訊息（外部）。 |
| 2 | 样式 | GlobalSuppressions.vb:8 | PROTECT(whole_file) | Roslyn `SuppressMessage` 類別字串；整檔為 IDE 中繼資料。 |
| 3 | 样式 | GlobalSuppressions.vb:9 | PROTECT(whole_file) | 同上。 |
| 4 | 样式 | GlobalSuppressions.vb:10 | PROTECT(whole_file) | 同上。 |
| 5 | 样式 | GlobalSuppressions.vb:11 | PROTECT(whole_file) | 同上。 |
| 6 | 样式 | GlobalSuppressions.vb:12 | PROTECT(whole_file) | 同上。 |
| 7 | 未能解析 | ModNet.vb:1161 | PROTECT | 比對 `ex.Message`；原始碼無此字串的 throw 點 → 外部 .NET/網路例外訊息。 |
| 8 | 无返回数据 | ModNet.vb:1161 | PROTECT | 比對 `ex.Message`；1120 的 throw 實際用「返回的 ContentLength 過多」，此字串無 throw 點 → 外部。 |
| 9 | 空间不足 | ModNet.vb:1161 | CONVERT | PCL 自身於 1034 `Throw ... " 盘空间不足，无法进行下载。"`（內部往返）。見下方「疑慮」。 |
| 10 | 空间不足 | ModNet.vb:1179 | CONVERT | 同 9。 |
| 11 | 自定义下载 | ModNet.vb:1926 | CONVERT | `Task.Name.Contains`；Task.Name 由我方原始碼字面量設定。 |
| 12 | 启动器日志.txt | ModCrash.vb:159 | PROTECT | 錯誤報告內檔名；報告 zip 為跨使用者/版本分享之產物，需固定簡體以互通。 |
| 13 | PCL2 启动器日志.txt | ModCrash.vb:159 | PROTECT | 同上。 |
| 14 | PCL 启动器日志.txt | ModCrash.vb:159 | PROTECT | 同上（並於匯出時 897 建立）。 |
| 15 | 以下为游戏输出的最后一段内容 | ModCrash.vb:160 | CONVERT | 產生端在行 78 為內插字串（無法對稱保護）；轉換使同版一致。見「疑慮」。 |
| 16 | 以下为游戏输出的最后一段内容 | ModCrash.vb:241 | CONVERT | 同 15。 |
| 17 | 确定了一种可能的解决方法，这样做可能会解决你的问题： | ModCrash.vb:624 | PROTECT | 比對 `LogMc`＝Fabric/遊戲日誌輸出（外部 zh_cn 遊戲翻譯）。 |
| 18 | 启动脚本.bat | ModCrash.vb:905 | PROTECT | 錯誤報告內檔名（895 建立、233 比對）；分享產物需固定簡體。 |
| 19 | https://optifine.net/downloads）查看 | ModCrash.vb:1039 | CONVERT | `Results.Add` 顯示用崩潰原因文字；URL 為 ASCII，僅「查看」為顯示中文。 |
| 20 | 无 | ModDownload.vb:1357 | CONVERT | PCL 自身 `Throw New Exception("无")`（675/733/787/942）內部哨兵值。 |
| 21 | 使用全局设置 | ModJava.vb:415 | CONVERT | 逐實例設定哨兵值，由原始碼設定。 |
| 22 | 密码错误 | ModLaunch.vb:831 | PROTECT | 比對伺服器 JSON `errorMessage`（外部驗證伺服器回應）。 |
| 23 | https://support.microsoft.com/zh-cn/...出生日期-837badbc-... | ModLaunch.vb:989 | PROTECT | 傳入 `OpenWebsite` 的真實 MS URL，簡體 slug 必須保留。 |
| 24 | https://zh.minecraft.wiki/w/数据包#数据包版本 | ModLaunch.vb:2072 | PROTECT | 註解中的 wiki URL，僅簡體有效。 |
| 25 | 当前文件夹 | ModMinecraft.vb:67 | CONVERT | `McFolder.Name` 由原始碼字面量設定；內部。 |
| 26 | , 统一通行证验证 | ModMinecraft.vb:818 | CONVERT | `Info +=` 顯示字串附加。 |
| 27 | , Authlib 验证 | ModMinecraft.vb:819 | CONVERT | 同上。 |
| 28 | 未知版本 | ModMinecraft.vb:867 | CONVERT | 內部哨兵值，於 758/768/773/778 `If(RegexSeek,"未知版本")` 設定。 |
| 29 | 未知版本 | ModMinecraft.vb:868 | CONVERT | 同上。 |
| 30 | 未知版本 | ModMinecraft.vb:869 | CONVERT | 同上。 |
| 31 | 未知版本 | ModMinecraft.vb:870 | CONVERT | 同上。 |
| 32 | 未知版本 | ModMinecraft.vb:1026 | CONVERT | 同上。 |
| 33 | 未知版本 | ModMinecraft.vb:1088 | CONVERT | 同上。 |
| 34 | 未知版本 | ModMinecraft.vb:1089 | CONVERT | 同上。 |
| 35 | 未知版本 | ModMinecraft.vb:2429 | CONVERT | 同上。 |
| 36 | 未知版本 | ModMinecraft.vb:2429 | CONVERT | 同上。 |
| 37 | 未知版本 | ModMinecraft.vb:2430 | CONVERT | 同上。 |
| 38 | 未知版本 | ModMinecraft.vb:2430 | CONVERT | 同上。 |
| 39 | 未知版本 | ModMinecraft.vb:2431 | CONVERT | 同上。 |
| 40 | 未知版本 | ModMinecraft.vb:2431 | CONVERT | 同上。 |
| 41 | 未知版本 | ModMinecraft.vb:2432 | CONVERT | 同上。 |
| 42 | 未知版本 | ModMinecraft.vb:2432 | CONVERT | 同上。 |
| 43 | 启动 | ModModpack.vb:801 | PROTECT | 比對 `Info.ProductName`（`FileVersionInfo` 之外部 exe PE 中繼資料）。 |
| 44 | https://www.baidu.com/test.json（填写这个路径） | ModEvent.vb:354 | CONVERT | 例外/範例顯示文字（baidu.com 為佔位範例）。 |
| 45 | https://www.baidu.com/test.xaml（同时也需要包含这个文件） | ModEvent.vb:355 | CONVERT | 同上。 |
| 46 | https://www.baidu.com/test.json（填写这个路径） | ModEvent.vb:367 | CONVERT | 同上。 |
| 47 | https://www.baidu.com/test.xaml（同时也需要包含这个文件） | ModEvent.vb:368 | CONVERT | 同上。 |
| 48 | 正在更新 Mod | LocalResourceLoaders.vb:13 | CONVERT | `Load.Text` 顯示。 |
| 49 | 正在加载 Mod 列表 | LocalResourceLoaders.vb:19 | CONVERT | 顯示。 |
| 50 | 版 | ResourceProject.vb:643 | CONVERT | 「版」於簡繁相同（no-op）；即使 Ex 為外部字幕亦不受轉換影響。 |
| 51 | 数据包 | ResourceSearcher.vb:320 | CONVERT | `Project.Tags` 於 ResourceProject:260 `Tags.Add("数据包")` 由我方設定（行 381 註解證實 Tags 已轉中文）；內部。 |
| 52 | [PCL 特供下载]  | ModDownloadLib.vb:95 | CONVERT | `Info` 顯示前綴。 |
| 53 | 生存测试 | ModDownloadLib.vb:317 | CONVERT | 版本 Id 分類分支；查無產生端，Mojang id 皆 ASCII（防禦/死碼）。低信心。 |
| 54 | 无 | PageDownloadInstall.xaml.vb:1165 | CONVERT | 比對 ModDownload 拋出的 `Exception("无")` 哨兵（內部）。 |
| 55 | 不是有效的 json 文件 | PageDownloadCompDetail.xaml.vb:42 | CONVERT | ModBase.vb:729 `Throw New Exception("不是有效的 json 文件")`（內部）。 |
| 56 | 全部 | PageDownloadCompDetail.xaml.vb:131 | CONVERT | `sender.Text` 下拉項文字由原始碼設定。 |
| 57 | 其他 | PageDownloadCompDetail.xaml.vb:224 | CONVERT | `Pair.Key` 分類鍵由原始碼設定。 |
| 58 | 预览版 | PageDownloadCompDetail.xaml.vb:378 | CONVERT | `GameVersions` 由 ResourceVersion:149/207 `Replace("-snapshot"," 预览版")` 產生（內部）。 |
| 59 | 全部 (也可自行输入) | PageResource.xaml.vb:123 | CONVERT | 下拉文字由原始碼設定。 |
| 60 | 不是有效的 json 文件 | PageResource.xaml.vb:190 | CONVERT | ModBase.vb:729 拋出（內部）。 |
| 61 | 使用全局设置 | PageInstanceSetup.xaml.vb:387 | CONVERT | 哨兵值由原始碼設定。 |
| 62 | 未找到可用的 Java | PageInstanceSetup.xaml.vb:412 | CONVERT | Combo 項 Content 由原始碼設定。 |
| 63 | 加载中…… | PageInstanceSetup.xaml.vb:412 | CONVERT | 同上。 |
| 64 | 第三方登录 | PageLaunchLeft.xaml.vb:339 | CONVERT | `LabTypeOne.Text` 預設由原始碼設定。 |
| 65 | 未设置自定义皮肤 | PageLaunchLeft.xaml.vb:389 | CONVERT | ModMinecraft.vb:1733 `Throw New Exception("用户未设置自定义皮肤")`（內部；子字串一同轉換）。 |
| 66 | 未设置自定义皮肤 | PageLaunchLeft.xaml.vb:511 | CONVERT | 同上。 |
| 67 | 未设置自定义皮肤 | PageLaunchLeft.xaml.vb:559 | CONVERT | 同上。 |
| 68 | 启动游戏 | PageLaunchLeft.xaml.vb:603 | CONVERT | `BtnLaunch.Text` 由原始碼設定。 |
| 69 | 下载游戏 | PageLaunchLeft.xaml.vb:605 | CONVERT | 同上。 |
| 70 | 结束处理 | PageLaunchLeft.xaml.vb:705 | CONVERT | `Loader.Name`（含「等待游戏窗口出现」）由原始碼設定。 |
| 71 | Minecraft 启动 | PageLaunchLeft.xaml.vb:732 | CONVERT | `Loader.RealParent.Name` 由原始碼設定。 |
| 72 | 注册账号 | PageLoginAuth.xaml.vb:73 | CONVERT | `BtnLink.Content` 由原始碼設定。 |
| 73 | 注册账号 | PageLoginNide.xaml.vb:73 | CONVERT | 同上。 |
| 74 | 国内 | PageLinkMain.xaml.vb:634 | PROTECT | `Node("tags")` 來自伺服器 JSON（外部 API 資料）。 |
| 75 | MC中继 | PageLinkMain.xaml.vb:634 | PROTECT | 同上。 |
| 76 | 联机模块 | PageLinkMain.xaml.vb:715 | CONVERT | `ProcessName` 源自 PCL 於 492 `Move(...,"联机模块.exe")` 自建之檔名（內部往返）。見「疑慮」。 |
| 77 | 联机模块 CLI | PageLinkMain.xaml.vb:715 | CONVERT | 同上（494 建立）。 |
| 78 | 指南 | PageOtherHelp.xaml.vb:37 | PROTECT | `Item.Types` 來自外部說明庫 JSON（ModMain:505）；且「指南」簡繁相同。 |
| 79 | 指南 | PageOtherHelp.xaml.vb:55 | PROTECT | 同上。 |
| 80 | 清空 | PageSelectLeft.xaml.vb:67 | CONVERT | 選單 Header 由原始碼設定（322 比對）。 |
| 81 | 清空 | PageSelectLeft.xaml.vb:322 | CONVERT | 同上。 |
| 82 | 收藏夹 | PageSelectRight.xaml.vb:75 | CONVERT | `CardName` 由原始碼設定。 |
| 83 | 未找到可用的 Java | PageSetupLaunch.xaml.vb:390 | CONVERT | Combo 項 Content 由原始碼設定。 |
| 84 | 加载中…… | PageSetupLaunch.xaml.vb:390 | CONVERT | 同上。 |
| 85 | · 反馈一个 Bug，在标记为 [完成] 后回复识别码要求解锁（右键打开反馈页面） | PageSetupUI.xaml.vb:36 | CONVERT | `ToolTip` 顯示文字由原始碼設定（賦值端）。 |
| 86 | 参数无效 | PageSetupUI.xaml.vb:141 | PROTECT | 比對 `ex.Message`＝GDI+/.NET ArgumentException（背景圖，OS 在地化，外部）。 |
| 87 | 参数无效 | PageSetupUI.xaml.vb:168 | PROTECT | 同上。 |
| 88 | 参数无效 | PageSetupUI.xaml.vb:186 | PROTECT | 同上。 |
| 89 | 点击 | PageSetupUI.xaml.vb:360 | CONVERT | 比對我方 ToolTip 文字（由原始碼設定，內部）。 |

## 疑慮 / 需覆核（reviewer double-check）

- **#9,#10 `空间不足`（ModNet.vb, CONVERT）**：PCL 自身於 1034 拋出「盘空间不足」故內部往返成立；但 .NET `IOException` 磁碟已滿訊息「磁盘空间不足」為外部簡體，轉換後檢查改為「空間不足」將**無法比對**該外部訊息。緩解：1034 的前置檢查已涵蓋 >50MB 下載（絕大多數會撐爆磁碟的情況）。若審核者偏好保險，可改為 PROTECT `空间不足` **並**額外保護 1034 的 " 盘空间不足，无法进行下载。"（因 exact-literal 語意，兩者需一併保護才不破壞內部路徑）。標記 DONE_WITH_CONCERNS。
- **#15,#16 `以下为游戏输出的最后一段内容`（ModCrash.vb, CONVERT）**：產生端行 78 為內插字串 `$"...：{vbCrLf}..."`，exact-literal 保護無法對稱涵蓋，故選 CONVERT 保同版一致。代價：分析他版分享的簡體啟動器日誌時，此標記比對失敗 → 該日誌被歸類為 ExtraLogFile 而非 MinecraftLog（優雅降級，不崩潰）。
- **#76,#77 `联机模块`/`联机模块 CLI`（CONVERT）**：程序名源自 PCL 於執行期把 easytier-core.exe 重新命名為「联机模块.exe」的原始碼字面量（492/494），屬內部往返，故 CONVERT；且該子字串亦嵌於大量顯示字串（「下载联机模块」等），保護會誤凍結顯示。代價：版本升級後，舊版以簡體命名殘留的程序不會被 715 的繁體檢查清除（一次性、可自癒，會重新解壓）。
- **#53 `生存测试`（CONVERT，低信心）**：查無任何產生端；與其並列的是 ASCII 的 Mojang id（c0.30_01c 等），推測為防禦性/死分支，故 CONVERT 為 no-op。若審核者知悉某外部簡體資料會流入此 Id，應改 PROTECT。
- **#50 `版`、#78/#79 `指南`**：簡繁相同（conversion-invariant），無論 PROTECT/CONVERT 對輸出皆無影響；`指南` 依外部資料規則列入 PROTECT，`版` 為避免污染保護清單而列 CONVERT。

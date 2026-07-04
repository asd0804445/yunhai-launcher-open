Public Class ExportOption
    Public Property Title As String
    Public Property Description As String
    Public Property Rules As String
    ''' <summary>
    ''' 如果 Rules 為空，則根據 ShowRules 的內容判斷是否應該顯示這個核取方塊。
    ''' 如果 ShowRules 也為空，則始終顯示。
    ''' </summary>
    Public Property ShowRules As String
    Public Property DefaultChecked As Boolean
    Public Property RequireModLoader As Boolean = False
    Public Property RequireOptiFine As Boolean = False
    Public Property RequireModLoaderOrOptiFine As Boolean = False
End Class

Public Class PageInstanceExport
    Implements IRefreshable

    Private CurrentInstance As String = ""
    Private Sub PageInstanceExport_Loaded() Handles Me.Loaded
        AniControlEnabled += 1
        If CurrentInstance <> PageInstanceLeft.Instance.PathVersion Then RefreshAll() '切換到了另一個版本，重置頁面
        CustomEventService.SetEventData(BtnAdvancedHelp,
            If(BuildType = BuildTypes.Release, "指南/整合包製作 - Public.json", "指南/整合包製作 - Snapshot.json"))
        AniControlEnabled -= 1
    End Sub
    Public Sub RefreshAll() Implements IRefreshable.Refresh
        Logger.Info($"重新整理匯出頁面")
        HintOptiFine.Visibility = If(PageInstanceLeft.Instance.Version.HasOptiFine, Visibility.Visible, Visibility.Collapsed)
        CurrentInstance = PageInstanceLeft.Instance.PathVersion
        TextExportName.Text = ""
        TextExportName.HintText = PageInstanceLeft.Instance.Name
        TextExportVersion.Text = ""
        TextExportVersion.HintText = "1.0.0"
        CheckAdvancedInclude.Checked = False
        CheckAdvancedModrinth.Checked = False
        GetExportOption(CheckOptionsBasic).Description = PageInstanceLeft.Instance.VersionDisplayName()
        ResetConfigOverrides()
        ReloadAllSubOptions()
        RefreshAllOptionsUI()
        PanBack.ScrollToHome()
    End Sub

#Region "子選項"
    Private SubOptionBlackList As String() = {"Quark Programmer Art.zip", "+ EuphoriaPatches_"}

    ''' <summary>
    ''' 動態生成子資料夾下的選項，例如資源包、存檔等。
    ''' </summary>
    Private Sub ReloadAllSubOptions()
        ReloadSubOptions(PanOptionsResourcePacks, True, True, "resourcepacks", "texturepacks")
        ReloadSubOptions(PanOptionsSaves, False, True, "saves")
        ReloadSubOptions(PanOptionsShaderPacks, True, True, "shaderpacks")
    End Sub

    Private Sub ReloadSubOptions(Panel As StackPanel, AcceptCompressedFile As Boolean, AcceptFolder As Boolean, ParamArray Folders As String())
        Panel.Children.Clear()
        For Each Folder In Folders
            Dim TargetFolder = DirectoryUtils.GetInfo(PageInstanceLeft.Instance.PathIndie & Folder)
            If Not TargetFolder.Exists() Then Continue For
            '查詢資料夾下的對應項
            If AcceptCompressedFile Then
                For Each File In TargetFolder.EnumerateFiles("*.zip").Concat(TargetFolder.EnumerateFiles("*.rar"))
                    If SubOptionBlackList.Any(Function(b) File.Name.Contains(b)) Then Continue For
                    Panel.Children.Add(New MyCheckBox With {. _
                        Tag = New ExportOption With {.Title = File.Name, .DefaultChecked = True, .Rules = EscapeUtils.LikePatternEscape($"{Folder}/{File.Name}")}})
                Next
            End If
            If AcceptFolder Then
                For Each SubFolder In TargetFolder.EnumerateDirectories().OrderByDescending(Function(f) f.LastWriteTime)
                    If SubOptionBlackList.Any(Function(b) SubFolder.Name.Contains(b)) Then Continue For
                    If Not SubFolder.EnumerateFileSystemInfos().Any() Then Continue For
                    Dim NewCheckBox As New MyCheckBox With {. _
                        Tag = New ExportOption With {.Title = SubFolder.Name, .DefaultChecked = True, .Rules = EscapeUtils.LikePatternEscape($"{Folder}/{SubFolder.Name}/")}}
                    If Panel Is PanOptionsSaves Then GetExportOption(NewCheckBox).Description = SubFolder.LastWriteTime.ToString("yyyy'/'MM'/'dd HH':'mm")
                    Panel.Children.Add(NewCheckBox)
                Next
            End If
        Next
    End Sub

#End Region

#Region "選項"

    ''' <summary>
    ''' 重新確認是否應該顯示每個選項，並將 ExportOption 同步到 UI。
    ''' </summary>
    Private Sub RefreshAllOptionsUI()
        '預先歸納所有至多二級的檔案/資料夾
        Dim AllEntries As New List(Of String)
        Dim IsValidDirectory = '檢查資料夾不為空
        Function(Folder As DirectoryInfo) As Boolean
            Try
                Return Folder.Exists AndAlso
                    Folder.EnumerateFileSystemInfos().Any(Function(i) Not SubOptionBlackList.Any(Function(b) i.Name.Contains(b)))
            Catch '一般是由於無法訪問，或是一個指向已不存在的資料夾的連結（例如使用 mklink 創造的 resource 資料夾連結）
                Return False
            End Try
        End Function
        Dim PathInfo = DirectoryUtils.GetInfo(PageInstanceLeft.Instance.PathIndie)
        AllEntries.AddRange(PathInfo.EnumerateFiles().Select(Function(f) f.Name))
        For Each SubFolder In PathInfo.EnumerateDirectories().Where(IsValidDirectory)
            AllEntries.Add($"{SubFolder.Name}\")
            AllEntries.AddRange(SubFolder.EnumerateFiles().Select(Function(f) $"{SubFolder.Name}\{f.Name}"))
            AllEntries.AddRange(SubFolder.EnumerateDirectories().Where(IsValidDirectory).Select(Function(d) $"{SubFolder.Name}\{d.Name}\"))
        Next
        Logger.Info($"共發現 {AllEntries.Count} 個可行的二級檔案/資料夾")
        '確認選項是否應該被顯示
        Dim IsVisible =
        Function(TargetOption As ExportOption) As Boolean
            '檢查需要 OptiFine 或 Mod 載入器
            If TargetOption.RequireOptiFine AndAlso Not PageInstanceLeft.Instance.Version.HasOptiFine Then Return False
            If TargetOption.RequireModLoader AndAlso Not PageInstanceLeft.Instance.Modable Then Return False
            If TargetOption.RequireModLoaderOrOptiFine AndAlso Not PageInstanceLeft.Instance.Version.HasOptiFine AndAlso Not PageInstanceLeft.Instance.Modable Then Return False
            '粗略檢查是否可能有符合規則的檔案/資料夾
            Return StandardizeLines(If(TargetOption.Rules, TargetOption.ShowRules).Split("|"c), True).Any(
            Function(Rule As String)
                If Rule.StartsWithF("!") Then Return False '只看正向規則
                '檢查前兩級
                Try
                    If AllEntries.Any(Function(Entry) Entry.Lower Like Rule.Lower) Then Return True
                Catch ex As Exception
                    Logger.Error(ex, $"錯誤的規則：{Rule}", LogBehavior.Toast)
                    Return False
                End Try
                '粗略檢查所有級
                Rule = Rule.Trim("*?".ToCharArray)
                If Rule.Split("\"c, True).Count >= 3 Then
                    If Rule.EndsWithF("\") Then
                        Return IsValidDirectory(DirectoryUtils.GetInfo(PageInstanceLeft.Instance.PathIndie & Rule)) '資料夾有效
                    Else
                        Return FileUtils.Exists(PageInstanceLeft.Instance.PathIndie & Rule) '檔案有效
                    End If
                Else
                    Return False
                End If
            End Function)
        End Function
        '逐個檢查選項
        For Each CheckBox In GetAllOptions(True)
            Dim TargetOption = GetExportOption(CheckBox)
            '名稱與簡介
            CheckBox.Inlines.Clear()
            CheckBox.Inlines.Add(New Run(TargetOption.Title))
            If Not String.IsNullOrEmpty(TargetOption.Description) Then
                CheckBox.Inlines.Add(New Run("   " & TargetOption.Description) With {.Foreground = ColorGray5})
            End If
            '可見性、預設勾選
            If String.IsNullOrEmpty(TargetOption.Rules) AndAlso String.IsNullOrEmpty(TargetOption.ShowRules) Then
                CheckBox.Visibility = Visibility.Visible
                CheckBox.Checked = TargetOption.DefaultChecked
            Else
                Dim Pass As Boolean = IsVisible(TargetOption)
                CheckBox.Visibility = If(Pass, Visibility.Visible, Visibility.Collapsed)
                CheckBox.Checked = TargetOption.DefaultChecked AndAlso Pass
            End If
        Next
    End Sub

    ''' <summary>
    ''' 對文本行進行標準化處理，以便使用 Like 進行匹配。
    ''' </summary>
    Private Iterator Function StandardizeLines(Raw As IEnumerable(Of String), AddSuffixStarToFolderPath As Boolean) As IEnumerable(Of String)
        For Each IgnoreLine In Raw
            IgnoreLine = IgnoreLine.Trim
            If IgnoreLine = "" OrElse IgnoreLine.StartsWithF("#") OrElse IgnoreLine.StartsWithF("=") Then Continue For
            IgnoreLine = IgnoreLine.Replace("/", "\")
            Yield IgnoreLine & If(IgnoreLine.EndsWithF("\") AndAlso AddSuffixStarToFolderPath, "*", "")
        Next
    End Function

    ''' <summary>
    ''' 獲取所有可作為選項的 CheckBox。
    ''' </summary>
    Private Iterator Function GetAllOptions(IncludeHidden As Boolean) As IEnumerable(Of MyCheckBox)
        For Each Element In PanOptions.Children
            If Not IncludeHidden AndAlso Element.Visibility <> Visibility.Visible Then Continue For
            If TypeOf Element Is MyCheckBox Then
                Yield Element
            ElseIf TypeOf Element Is StackPanel Then
                For Each SubElement In DirectCast(Element, StackPanel).Children
                    If Not IncludeHidden AndAlso SubElement.Visibility <> Visibility.Visible Then Continue For
                    If TypeOf SubElement Is MyCheckBox Then Yield SubElement
                Next
            End If
        Next
    End Function

    ''' <summary>
    ''' 獲取該 CheckBox 對應的 ExportOption。
    ''' </summary>
    Private Function GetExportOption(CheckBox As MyCheckBox) As ExportOption
        Return CType(CheckBox.Tag, ExportOption)
    End Function

#End Region

#Region "配置檔案"
    Private Const Sperator As String = "=============================================================="

    ' ================ 匯出內容段 ================

    ''' <summary>
    ''' 從配置檔案中讀取的規則。
    ''' 如果不為 Nothing，則會覆寫當前勾選的規則並停用對應 UI。
    ''' </summary>
    Private Property RulesOverrides As List(Of String)
        Get
            Return _RulesOverrides
        End Get
        Set(value As List(Of String))
            _RulesOverrides = value
            If value Is Nothing Then
                BtnOverrideCancel.Visibility = Visibility.Collapsed
                PanOptions.Visibility = Visibility.Visible
                CardOptions.Inlines.Clear()
                CardOptions.Inlines.Add(New Run("匯出內容列表") With {.FontWeight = FontWeights.Bold})
            Else
                BtnOverrideCancel.Visibility = Visibility.Visible
                PanOptions.Visibility = Visibility.Collapsed
                CardOptions.Inlines.Clear()
                CardOptions.Inlines.Add(New Run("匯出內容列表:    ") With {.FontWeight = FontWeights.Bold})
                CardOptions.Inlines.Add(New Run("從配置檔案中讀取") With {.FontWeight = FontWeights.Normal})
            End If
        End Set
    End Property
    Private _RulesOverrides As List(Of String) = Nothing
    ''' <summary>
    ''' 獲取當前實際生效的所有規則。
    ''' </summary>
    Private Iterator Function GetAllRules() As IEnumerable(Of String)
        If RulesOverrides IsNot Nothing Then
            '返回覆蓋的列表
            For Each Rule In RulesOverrides
                Yield Rule
            Next
        Else
            '從當前勾選的所有選項中獲取所有規則行
            Yield ""
            Yield "# 修改下方的規則以控制需要匯出的內容。"
            Yield "# 以 ! 開頭以反選。可以使用 *、?、[] 萬用字元。靠後的行覆蓋靠前的。"
            Yield ""
            For Each CheckBox In GetAllOptions(False)
                If Not CheckBox.Checked Then Continue For
                Dim TargetOption = GetExportOption(CheckBox)
                If TargetOption.Rules Is Nothing Then Continue For
                Yield $"# {TargetOption.Title}"
                For Each Rule In TargetOption.Rules.Split("|"c)
                    Yield Rule
                Next
                Yield ""
            Next
            Yield "# 排除的檔案"
            Yield "!*.log"
            Yield "!*.dat_old"
            Yield "!*.BakaCoreInfo"
            Yield "!hmclversion.cfg"
            Yield "!log4j2.xml"
            Yield ""
        End If
    End Function

    ' ================ 追加內容段 ================

    Private ExtraFiles As List(Of String) = Nothing
    ''' <summary>
    ''' 獲取當前實際生效的追加內容。
    ''' </summary>
    Private Iterator Function GetExtraFileLines() As IEnumerable(Of String)
        If ExtraFiles IsNot Nothing Then
            '返回覆蓋的列表
            For Each File In ExtraFiles
                Yield File
            Next
        Else
            '從當前勾選的所有選項中獲取所有規則行
            Yield ""
            Yield "# 如果想將額外的檔案自動放到壓縮包根目錄中，可以將它們的路徑寫在下方。"
            Yield "# 必須是完整路徑。每行中，若以 \ 結尾則代表是資料夾，不以 \ 結尾則代表是檔案。"
            Yield ""
        End If
    End Function

    ' ================ 重置 ================

    ''' <summary>
    ''' 重置配置檔案所帶來的影響。
    ''' </summary>
    Private Sub ResetConfigOverrides()
        RulesOverrides = Nothing
        ConfigPackPath = Nothing
        ExtraFiles = Nothing
        PanBack.ScrollToHome()
    End Sub
    Private Sub CardOptions_MouseLeftButtonDown() Handles CardOptions.MouseLeftButtonDown
        If RulesOverrides Is Nothing Then Return
        ResetConfigOverrides()
    End Sub

    ' ================ 儲存 / 讀取 ================

    '儲存配置檔案
    Private Sub ExportConfig() Handles BtnAdvancedExport.Click
        Try
            Dim ConfigPath As String = Dialogs.SaveFile("選擇檔案位置", "export_config.txt", Settings.Get(Of String)("CacheExportConfig"), {("txt", "整合包匯出配置")})
            If ConfigPath Is Nothing Then Return
            Settings.Set("CacheExportConfig", ConfigPath)
            Dim ConfigLines As New List(Of String)
            'ini 段
            ConfigLines.Add("Name:" & TextExportName.Text)
            ConfigLines.Add("Version:" & TextExportVersion.Text)
            ConfigLines.Add("")
            ConfigLines.Add("# 是否打包正式版 PCL，以便沒有啟動器的玩家安裝整合包。")
            ConfigLines.Add("IncludeLauncher:" & CheckOptionsPcl.Checked)
            ConfigLines.Add("")
            ConfigLines.Add("# 是否打包 PCL 個性化內容，例如功能隱藏設定、主頁、背景音樂和圖片等。")
            ConfigLines.Add("IncludeLauncherCustom:" & CheckOptionsPclCustom.Checked)
            ConfigLines.Add("")
            ConfigLines.Add("# 是否將 Mod、資源包、光影包的檔案直接放入整合包中，這樣在匯入時就無需聯網下載它們。")
            ConfigLines.Add("# 建議僅在無法穩定連線 CurseForge 或 Modrinth 時才考慮啟用。")
            ConfigLines.Add("# 二次分發可能違反使用協議，請儘量不要公開發布包含資原始檔的整合包！")
            ConfigLines.Add("DontCheckHostedAssets:" & CheckAdvancedInclude.Checked)
            ConfigLines.Add("")
            ConfigLines.Add("# 若資源未在 Modrinth 上託管，則將其原始檔案直接放入整合包中。")
            ConfigLines.Add("# 如果你想將整合包上傳到 Modrinth，這能幫助你分辨哪些檔案未在 Modrinth 上託管。")
            ConfigLines.Add("# 此選項與 DontCheckHostedAssets 衝突。")
            ConfigLines.Add("ModrinthUploadMode:" & CheckAdvancedModrinth.Checked)
            ConfigLines.Add("")
            ConfigLines.Add("# 匯出的檔案的存放位置。")
            ConfigLines.Add("# 若設定了此項，在匯出時會直接將檔案放到此路徑，不會彈窗要求選擇。")
            ConfigLines.Add("# 若 IncludeLauncher 為 True，應以 .zip 結尾；若為 False，應以 .mrpack 結尾。")
            ConfigLines.Add("PackPath:" & If(ConfigPackPath, ""))
            ConfigLines.Add("")
            '匯出內容段
            ConfigLines.Add(Sperator)
            ConfigLines.AddRange(GetAllRules())
            '追加內容段
            ConfigLines.Add(Sperator)
            ConfigLines.AddRange(GetExtraFileLines())
            '結束
            FileUtils.Write(ConfigPath, ConfigLines.Join(vbCrLf))
            Hint("已儲存配置檔案：" & ConfigPath, HintType.Green)
            OpenExplorer(ConfigPath)
        Catch ex As Exception
            Logger.Error(ex, "儲存配置失敗", LogBehavior.Alert)
        End Try
    End Sub
    '讀取配置檔案
    Private Sub ImportConfig() Handles BtnAdvancedImport.Click
        Try
            Dim ConfigPath As String = Dialogs.SelectFile("選擇配置檔案", False, Settings.Get(Of String)("CacheExportConfig"), {({"txt"}, "整合包匯出配置")}).FirstOrDefault()
            If String.IsNullOrEmpty(ConfigPath) Then Return
            Settings.Set("CacheExportConfig", ConfigPath)
            Dim Segments As String() = FileUtils.ReadAsString(ConfigPath).Split(Sperator)
            'ini 段
            Dim Ini As New Dictionary(Of String, String)
            For Each Line In Segments(0).SplitLines(True)
                Line = Line.Trim
                If Line = "" OrElse Line.StartsWithF("#") OrElse Line.StartsWithF("=") Then Continue For
                Dim Index As Integer = Line.IndexOfF(":")
                If Index > 0 Then Ini(Line.Substring(0, Index)) = Line.Substring(Index + 1)
            Next
            TextExportName.Text = Ini.GetOrDefault("Name", "")
            TextExportVersion.Text = Ini.GetOrDefault("Version", "")
            CheckOptionsPcl.Checked = Ini.GetOrDefault("IncludeLauncher", True)
            CheckOptionsPclCustom.Checked = Ini.GetOrDefault("IncludeLauncherCustom", True)
            CheckAdvancedInclude.Checked = Ini.GetOrDefault("DontCheckHostedAssets", False)
            If Not CheckAdvancedInclude.Checked Then CheckAdvancedModrinth.Checked = Ini.GetOrDefault("ModrinthUploadMode", False) '#7979，加個特判
            ConfigPackPath = Ini.GetOrDefault("PackPath", Nothing)
            '匯出內容段
            RulesOverrides = Segments(1).SplitLines(True).ToList
            '追加內容段
            If Segments.Length > 2 Then
                ExtraFiles = Segments(2).SplitLines(True).ToList
            Else
                ExtraFiles = Nothing
            End If
            '結束
            Hint("已讀取配置檔案：" & ConfigPath, HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "讀取配置失敗", LogBehavior.Alert)
        End Try
    End Sub

#End Region

#Region "匯出"

    ''' <summary>
    ''' 配置檔案中指定的匯出位置。
    ''' </summary>
    Private ConfigPackPath As String = Nothing

    ''' <summary>
    ''' 開始匯出。
    ''' </summary>
    Private Sub StartExport() Handles BtnExport.Click
        Dim PackName As String = If(String.IsNullOrEmpty(TextExportName.Text), TextExportName.HintText, TextExportName.Text)
        Dim PackVersion As String = If(String.IsNullOrEmpty(TextExportVersion.Text), "1.0.0", TextExportVersion.Text)

        '重複任務檢查
        Dim LoaderName As String = $"匯出整合包：" & PackName
        For Each OngoingLoader In LoaderTaskbar
            If OngoingLoader.Name <> LoaderName Then Continue For
            FrmMain.PageChange(FormMain.PageType.DownloadManager)
            Return
        Next

        '確認匯出位置
        Dim PackPath As String = Nothing
        If Not String.IsNullOrWhiteSpace(ConfigPackPath) AndAlso
           (Not ConfigPackPath.EndsWithF("\") AndAlso Not ConfigPackPath.EndsWithF("/")) Then
            Try
                DirectoryUtils.Create(PathUtils.RemoveLastPart(ConfigPackPath))
                PackPath = ConfigPackPath
                Logger.Info($"使用配置檔案中指定的匯出路徑：{ConfigPackPath}")
            Catch ex As Exception
                Logger.Warn(ex, $"無法使用配置檔案中指定的匯出路徑（{ConfigPackPath}）")
                If MyMsgBox($"指定的路徑：{ConfigPackPath}{vbCrLf}{vbCrLf}{ex.GetDisplay(True)}", "無法使用配置檔案中指定的匯出路徑", "確定", "取消") = 2 Then Return
            End Try
        End If
        If PackPath Is Nothing Then
            Dim Extensions As New List(Of (Extension As String, Display As String))
            Extensions.Add(("zip", "壓縮檔案"))
            If Not CheckOptionsPcl.Checked Then Extensions.Add(("mrpack", "Modrinth 整合包檔案"))
            PackPath = Dialogs.SaveFile("選擇匯出位置",
                PackName & If(String.IsNullOrEmpty(TextExportVersion.Text), "", " " & TextExportVersion.Text), filter:=Extensions)
            Logger.Info($"手動指定的匯出路徑：{PackPath}")
        End If
        If PackPath Is Nothing Then Return

        '快取所需引數
        Dim CacheFolder = RequestTaskTempFolder()
        Dim OverridesFolder = CacheFolder & "modpack\overrides\"
        Dim McVersion = PageInstanceLeft.Instance
        Dim PathIndie As String = McVersion.PathIndie
        Dim CheckHostedAssets As Boolean = Not CheckAdvancedInclude.Checked
        Dim ModrinthUploadMode As Boolean = CheckAdvancedModrinth.Checked
        Dim IncludePCL As Boolean = CheckOptionsPcl.Checked
        Dim IncludePCLCustom As Boolean = IncludePCL AndAlso CheckOptionsPclCustom.Checked
        Dim AllRules = StandardizeLines(GetAllRules(), True).ToList()
        Dim AllExtraFiles = StandardizeLines(GetExtraFileLines(), False).ToList()
        Logger.Info($"準備匯出整合包，共有 {AllRules.Count} 條規則，{AllExtraFiles.Count} 條追加內容行")

        '構造步驟載入器
        Dim Loaders As New List(Of LoaderBase)

#Region "準備 PCL 檔案"

        If BuildType <> BuildTypes.Release AndAlso IncludePCL Then
            Loaders.Add(New LoaderTask(Of Integer, Integer)("下載 PCL 正式版",
            Sub(Loader As LoaderTask(Of Integer, Integer))
                DownloadLatestPCL(Loader)
                FileUtils.Copy(PathTemp & "Latest.exe", CacheFolder & "Plain Craft Launcher.exe")
            End Sub) With {.ProgressWeight = 0.5, .Block = False})
        End If

#End Region

#Region "複製檔案"

        Loaders.Add(New LoaderTask(Of Integer, List(Of LocalResourceFile))("複製匯出內容",
        Sub(Loader As LoaderTask(Of Integer, List(Of LocalResourceFile)))
            Loader.Output = New List(Of LocalResourceFile)
            '複製版本檔案
            Dim Progress As Integer = 0
            Dim SearchFolder As Action(Of DirectoryInfo)
            SearchFolder =
            Sub(Folder As DirectoryInfo)
                '資料夾：進一步搜尋
                For Each SubFolder In Folder.EnumerateDirectories("*", SearchOption.TopDirectoryOnly)
                    '跳過部分又沒用檔案又多的資料夾，加快搜索
                    If {"assets", "versions", "libraries"}.Contains(SubFolder.Name) AndAlso PathIndie = PathUtils.RemoveExtendedPrefix(Folder.FullName) Then Continue For
                    If {"structureCacheV1", ".fabric", ".git", "avatar-cache", "cosmetic-cache"}.Contains(SubFolder.Name) Then Continue For
                    SearchFolder(SubFolder)
                Next
                '檔案：檢查規則並複製
                For Each Entry In Folder.EnumerateFiles("*", SearchOption.TopDirectoryOnly)
                    Dim RelativePath As String = Entry.FullName.AfterFirst(PathIndie)
                    '檢查規則
                    Dim ShouldKeep As Boolean = False
                    For Each Rule In AllRules
                        Dim Revert = Rule.StartsWithF("!")
                        If RelativePath.Lower Like Rule.TrimStart("!").Lower Then ShouldKeep = Not Revert
                    Next
                    If Not ShouldKeep Then Continue For
                    Dim TargetPath As String = OverridesFolder & RelativePath
                    FileUtils.Copy(Entry.FullName, TargetPath)
                    '若為壓縮包，考慮聯網獲取路徑
                    If CheckHostedAssets AndAlso
                       {".zip", ".rar", ".jar", ".disabled", ".old"}.Contains(Entry.Extension.Lower) AndAlso
                       {"mods", "packs", "openloader", "resource"}.Any(Function(s) RelativePath.Contains(s)) Then
                        Dim ModFile As New LocalResourceFile(TargetPath)
                        Dim Unused = ModFile.ModrinthHash '提前計算 Hash
                        Unused = ModFile.CurseForgeHash
                        Loader.Output.Add(ModFile)
                    End If
                    '更新進度（進度並不準確，主要突出一個我還沒似）
                    Progress += 1
                    If Progress = 25 Then
                        Loader.Progress += (0.94 - Loader.Progress) * 0.012
                        Progress = 0
                    End If
                Next
            End Sub
            SearchFolder(DirectoryUtils.GetInfo(PathIndie))
            Logger.Info($"複製 overrides 檔案完成，有 {Loader.Output.Count} 個檔案需要聯網檢查")
            Loader.Progress = 0.95
            '複製追加內容到根目錄
            Dim BaseFolder As String = If(IncludePCL, CacheFolder, CacheFolder & "modpack\")
            For Each Line In AllExtraFiles
                If Line.EndsWithF("\") OrElse Line.EndsWithF("/") Then
                    If DirectoryUtils.Exists(Line) Then
                        DirectoryUtils.Copy(Line, BaseFolder & PathUtils.GetLastPart(Line) & "\")
                    Else
                        Hint($"未找到配置檔案中指定的資料夾：{Line}", HintType.Red)
                    End If
                Else
                    If FileUtils.Exists(Line) Then
                        FileUtils.Copy(Line, BaseFolder & PathUtils.GetLastPart(Line))
                    Else
                        Hint($"未找到配置檔案中指定的單個檔案：{Line}", HintType.Red)
                    End If
                End If
            Next
            Loader.Progress = 0.97
            '複製 PCL 版本設定
            If DirectoryUtils.Exists(McVersion.PathVersion & "PCL\") Then DirectoryUtils.Copy(McVersion.PathVersion & "PCL\", OverridesFolder & "PCL\")
            WriteIni(OverridesFolder & "PCL\Setup.ini", "IsStar", False)
            '複製 PCL 本體（正式版）
            If BuildType = BuildTypes.Release AndAlso IncludePCL Then FileUtils.Copy(PathExe, CacheFolder & "Plain Craft Launcher.exe")
            '複製 PCL 個性化內容
            If IncludePCLCustom Then
                If DirectoryUtils.Exists(PathExeFolder & "PCL\Pictures\") Then DirectoryUtils.Copy(PathExeFolder & "PCL\Pictures\", CacheFolder & "PCL\Pictures\")
                If DirectoryUtils.Exists(PathExeFolder & "PCL\Musics\") Then DirectoryUtils.Copy(PathExeFolder & "PCL\Musics\", CacheFolder & "PCL\Musics\")
                If DirectoryUtils.Exists(PathExeFolder & "PCL\Help\") Then DirectoryUtils.Copy(PathExeFolder & "PCL\Help\", CacheFolder & "PCL\Help\")
                If FileUtils.Exists(PathExeFolder & "PCL\Custom.xaml") Then FileUtils.Copy(PathExeFolder & "PCL\Custom.xaml", CacheFolder & "PCL\Custom.xaml")
                If FileUtils.Exists(PathExeFolder & "PCL\Setup.ini") Then FileUtils.Copy(PathExeFolder & "PCL\Setup.ini", CacheFolder & "PCL\Setup.ini")
                If FileUtils.Exists(PathExeFolder & "PCL\hints.txt") Then FileUtils.Copy(PathExeFolder & "PCL\hints.txt", CacheFolder & "PCL\hints.txt")
                If FileUtils.Exists(PathExeFolder & "PCL\Logo.png") Then FileUtils.Copy(PathExeFolder & "PCL\Logo.png", CacheFolder & "PCL\Logo.png")
            End If
        End Sub) With {.ProgressWeight = 5})

#End Region

#Region "聯網檢查"

        Loaders.Add(New LoaderTask(Of List(Of LocalResourceFile), Dictionary(Of LocalResourceFile, List(Of String)))("聯網獲取檔案資訊",
        Sub(Loader As LoaderTask(Of List(Of LocalResourceFile), Dictionary(Of LocalResourceFile, List(Of String))))
            Loader.Output = New Dictionary(Of LocalResourceFile, List(Of String))
            If Not CheckHostedAssets Then Logger.Info($"要求跳過聯網獲取步驟") : Return
            If Not Loader.Input.Any Then Logger.Info($"沒有需要聯網檢查的檔案，跳過聯網獲取步驟") : Return

            '分平臺獲取下載地址
            Dim EndedThreadCount As Integer = 0, FailedExceptions As New List(Of Exception)

            '從 Modrinth 獲取資訊
            RunInNewThread(
            Sub()
                Try
                    Dim ModrinthHashes = Loader.Input.Select(Function(m) m.ModrinthHash)
                    Dim ModrinthRaw As JObject = DlModRequest("https://api.modrinth.com/v2/version_files", HttpMethod.Post,
                        $"{{""hashes"": [""{ModrinthHashes.Join(""",""")}""], ""algorithm"": ""sha1""}}", "application/json")
                    For Each ModFile In Loader.Input
                        '查詢對應的檔案
                        If Not ModrinthRaw.ContainsKey(ModFile.ModrinthHash) Then Continue For
                        If ModrinthRaw(ModFile.ModrinthHash)?("files")?(0)("hashes")?("sha1") <> ModFile.ModrinthHash Then Continue For
                        '寫入下載地址
                        Loader.Output.AddIntoValueCollection(ModFile, ModrinthRaw(ModFile.ModrinthHash)("files")(0)("url"))
                    Next
                    Logger.Info($"從 Modrinth 獲取到 {ModrinthRaw.Count} 個本地資源項的對應資訊")
                Catch ex As Exception
                    Logger.Warn(ex, "從 Modrinth 獲取本地 Mod 資訊失敗")
                    FailedExceptions.Add(ex)
                Finally
                    EndedThreadCount += 1
                    Loader.Progress += 0.45
                End Try
            End Sub, "Modrinth - " & LoaderName)

            '從 CurseForge 獲取資訊
            RunInNewThread(
            Sub()
                Try
                    If ModrinthUploadMode Then Return 'Modrinth 上傳模式下，不從 CurseForge 獲取資訊
                    Dim CurseForgeHashes = Loader.Input.Select(Function(m) m.CurseForgeHash)
                    Dim CurseForgeRaw As JContainer = DlModRequest("https://api.curseforge.com/v1/fingerprints/432/", HttpMethod.Post,
                        $"{{""fingerprints"": [{CurseForgeHashes.Join(",")}]}}", "application/json")("data")("exactMatches")
                    For Each ResultJson As JObject In CurseForgeRaw
                        If Not ResultJson.ContainsKey("file") Then Continue For
                        Dim File As JObject = ResultJson("file")
                        If String.IsNullOrEmpty(File("downloadUrl")) Then Continue For
                        '查詢對應的檔案
                        Dim ModFile As LocalResourceFile = Loader.Input.FirstOrDefault(Function(m) m.CurseForgeHash = File("fileFingerprint").ToObject(Of UInteger))
                        If ModFile Is Nothing Then Continue For
                        '寫入下載地址
                        For Each Address In ResourceVersion.ParseCurseForgeDownloadUrls(File("downloadUrl").ToString)
                            Loader.Output.AddIntoValueCollection(ModFile, Address)
                        Next
                    Next
                    Logger.Info($"從 CurseForge 獲取到 {CurseForgeRaw.Count} 個本地資源項的對應資訊")
                Catch ex As Exception
                    Logger.Warn(ex, "從 CurseForge 獲取本地 Mod 資訊失敗")
                    FailedExceptions.Add(ex)
                Finally
                    EndedThreadCount += 1
                    Loader.Progress += 0.45
                End Try
            End Sub, "CurseForge - " & LoaderName)

            '等待執行緒結束
            Do Until EndedThreadCount = 2
                If Loader.IsInterrupted Then Return
                Thread.Sleep(10)
            Loop

            '若失敗，確認是否繼續
            If FailedExceptions.Count = 1 Then
                If MyMsgBox("聯網獲取部分檔案資訊失敗，是否繼續匯出？" & vbCrLf & vbCrLf &
                            "若繼續，無法獲取資訊的檔案將被直接打包。" & vbCrLf &
                            "由於二次分發可能違反使用協議，請儘量不要公開發布匯出的整合包！",
                            "部分檔案資訊獲取失敗", "繼續", "取消") = 2 Then Throw FailedExceptions.First
            ElseIf FailedExceptions.Count > 1 Then
                If MyMsgBox("聯網獲取檔案資訊失敗，是否繼續匯出？" & vbCrLf & vbCrLf &
                            "若繼續，所有檔案都將被直接打包。" & vbCrLf &
                            "由於二次分發可能違反使用協議，請儘量不要公開發布匯出的整合包！",
                            "檔案資訊獲取失敗", "繼續", "取消") = 2 Then Throw FailedExceptions.First
            End If
        End Sub) With {.Show = CheckHostedAssets, .ProgressWeight = If(CheckHostedAssets, 2, 0.01)})

#End Region

#Region "生成壓縮包"

        Loaders.Add(New LoaderTask(Of Dictionary(Of LocalResourceFile, List(Of String)), Integer)("生成壓縮包",
        Sub(Loader As LoaderTask(Of Dictionary(Of LocalResourceFile, List(Of String)), Integer))
            '整理檔案列表
            Dim Files As New JArray
            For Each Pair In Loader.Input
                Dim ModFile As LocalResourceFile = Pair.Key
                Files.Add(New JObject From {
                    {"path", PathUtils.RemoveExtendedPrefix(ModFile.File.FullName).AfterFirst(OverridesFolder).Replace("\", "/")},
                    {"hashes", New JObject From {{"sha1", ModFile.ModrinthHash}, {"sha512", CryptographyUtils.ComputeFileHash(ModFile.File.FullName, CryptographyUtils.HashMethod.Sha512)}}},
                    {"downloads", New JArray(Pair.Value.OrderBy(Function(u) u.Contains("modrinth.com")))}, '不優先選擇 Modrinth
                    {"fileSize", ModFile.File.Length}
                })
                ModFile.File.Delete()
            Next
            Loader.Progress = 0.2
            '匯出最終 JSON 檔案
            Dim Dependencies As New JObject From {{"minecraft", McVersion.Version.VanillaName}}
            If McVersion.Version.HasForge Then Dependencies.Add("forge", McVersion.Version.Forge)
            If McVersion.Version.HasFabric Then Dependencies.Add("fabric-loader", McVersion.Version.Fabric)
            If McVersion.Version.HasNeoForge Then Dependencies.Add("neoforge", McVersion.Version.NeoForge)
            Dim ResultJson As New JObject From {
                {"game", "minecraft"},
                {"formatVersion", 1},
                {"versionId", PackVersion},
                {"name", PackName},
                {"summary", McVersion.Info},
                {"files", Files},
                {"dependencies", Dependencies}
            }
            FileUtils.Write(CacheFolder & "modpack\modrinth.index.json", ResultJson.ToString(Newtonsoft.Json.Formatting.Indented))
            '打包
            If IncludePCL Then
                '首次壓縮整合包
                FileUtils.CreateZipFromDirectory(CacheFolder & "modpack.mrpack", CacheFolder & "modpack\")
                Loader.Progress = 0.5
                DirectoryUtils.Delete(CacheFolder & "modpack\")
                Loader.Progress = 0.6
                '二次壓縮整合包
                FileUtils.CreateZipFromDirectory(PackPath, CacheFolder)
                Loader.Progress = 0.9
            Else
                '直接壓縮整合包
                FileUtils.CreateZipFromDirectory(PackPath, CacheFolder & "modpack\")
                Loader.Progress = 0.8
            End If
            OpenExplorer(PackPath)
        End Sub) With {.ProgressWeight = 6})

#End Region

        '啟動
        Dim MainLoader As New LoaderCombo(Of String)(LoaderName, Loaders) With {.OnStateChanged = AddressOf LoaderStateChangedHintOnly}
        MainLoader.Start()
        LoaderTaskbarAdd(MainLoader)
        FrmMain.BtnExtraDownload.ShowRefresh()
        FrmMain.BtnExtraDownload.Ribble()
        FrmMain.PageChange(FormMain.PageType.DownloadManager)
    End Sub

#End Region

    '自動填寫整合包名稱
    Private Sub TextExportName_GotFocus() Handles TextExportName.GotFocus
        If TextExportName.Text = "" Then
            TextExportName.Text = TextExportName.HintText
            TextExportName.SelectionStart = TextExportName.Text.Length
        End If
    End Sub

    '勾選打包資原始檔時，禁止開啟 Modrinth 上傳模式
    Private Sub CheckAdvancedInclude_Change(sender As Object, user As Boolean) Handles CheckAdvancedInclude.Change
        If CheckAdvancedInclude.Checked Then CheckAdvancedModrinth.Checked = False
        CheckAdvancedModrinth.IsEnabled = Not CheckAdvancedInclude.Checked
    End Sub

End Class

Public Class PageInstanceMod
    Implements IRefreshable

#Region "初始化"

    Private IsLoad As Boolean = False
    Public Sub PageOther_Loaded() Handles Me.Loaded

        If FrmMain.PageLast.Page <> FormMain.PageType.ResourceDetail Then PanBack.ScrollToHome()
        AniControlEnabled += 1
        SelectedMods.Clear()
        ReloadModList()
        ChangeAllSelected(False)
        AniControlEnabled -= 1

        '非重複載入部分
        If IsLoad Then Return
        IsLoad = True

        AddHandler FrmMain.KeyDown, AddressOf FrmMain_KeyDown
        '調整按鈕邊距（這玩意兒沒法從 XAML 改）
        For Each Btn As MyRadioButton In PanFilter.Children
            Btn.LabText.Margin = New Thickness(-2, 0, 8, 0)
        Next

    End Sub
    ''' <summary>
    ''' 重新整理 Mod 列表。
    ''' </summary>
    Public Sub ReloadModList(Optional ForceReload As Boolean = False)
        If Not LoaderRun(If(ForceReload, LoaderFolderRunType.ForceRun, LoaderFolderRunType.RunOnUpdated)) Then Return
        Logger.Info("已重新整理 Mod 列表")
        Filter = FilterType.All
        PanBack.ScrollToHome()
        SearchBox.Text = ""
    End Sub
    '強制重新整理
    Private Sub RefreshSelf() Implements IRefreshable.Refresh
        Refresh()
    End Sub
    Public Shared Sub Refresh()
        Try
            ResourceProject.Cache.Clear()
            ResourceVersion.ProjectFilesCache.Clear()
            FileUtils.Delete(PathTemp & "Cache\LocalMod.json")
            Logger.Info("由於點選重新整理按鈕，清理本地 Mod 資訊快取")
        Catch ex As Exception
            Logger.Warn(ex, "強制重新整理時清理本地 Mod 資訊快取失敗")
        End Try
        If FrmInstanceMod IsNot Nothing Then FrmInstanceMod.ReloadModList(True) '無需 Else，還沒載入刷個鬼的新
        FrmInstanceLeft.ItemMod.Checked = True
        Hint("正在重新整理……", Log:=False)
    End Sub

    Private Sub LoaderInit() Handles Me.Initialized
        PageLoaderInit(Load, PanLoad, PanAllBack, Nothing, LocalResourceLoader, AddressOf LoadUIFromLoaderOutput, AutoRun:=False)
    End Sub
    Private Sub Load_Click(sender As Object, e As MouseButtonEventArgs) Handles Load.Click
        If LocalResourceLoader.State = LoadState.Failed Then LoaderRun(LoaderFolderRunType.ForceRun)
    End Sub
    Public Function LoaderRun(Type As LoaderFolderRunType) As Boolean
        Return LoaderFolderRun(LocalResourceLoader, PageInstanceLeft.Instance.PathIndie & "mods\", Type)
    End Function

#End Region

#Region "UI 化"

    ''' <summary>
    ''' 已載入的 Mod UI 快取，不確保按顯示順序排列。Key 為 Mod 的 RawFileName。
    ''' </summary>
    Public ModItems As New ConcurrentDictionary(Of String, MyLocalModItem)
    ''' <summary>
    ''' 將載入器結果的 Mod 列表載入為 UI。
    ''' </summary>
    Private Sub LoadUIFromLoaderOutput()
        Try
            '判斷應該顯示哪一個頁面
            If LocalResourceLoader.Output.Any() Then
                PanBack.Visibility = Visibility.Visible
                PanEmpty.Visibility = Visibility.Collapsed
            Else
                PanEmpty.Visibility = Visibility.Visible
                PanBack.Visibility = Visibility.Collapsed
                Return
            End If
            '修改快取
            ModItems.Clear()
            For Each ModEntity As LocalResourceFile In LocalResourceLoader.Output
                ModItems(ModEntity.EnabledName) = McModListItem(ModEntity)
            Next
            '顯示結果
            Filter = FilterType.All
            SearchBox.Text = "" '這會觸發結果重新整理，所以需要在 ModItems 更新之後，詳見 #3124 的影片
            RefreshUI()
        Catch ex As Exception
            Logger.Error(ex, "載入 Mod 列表 UI 失敗")
        End Try
    End Sub
    Private Function McModListItem(Entry As LocalResourceFile) As MyLocalModItem
        AniControlEnabled += 1
        Dim NewItem As New MyLocalModItem With {.SnapsToDevicePixels = True, .Entry = Entry,
            .ButtonHandler = AddressOf McModContent, .Checked = SelectedMods.Contains(Entry.EnabledName)}
        AddHandler Entry.OnUpdate, Sub() RunInUi(AddressOf NewItem.Refresh)
        AniControlEnabled -= 1
        Return NewItem
    End Function
    Private Sub McModContent(sender As MyLocalModItem, e As EventArgs)
        '點選事件
        AddHandler sender.Changed, AddressOf CheckChanged
        AddHandler sender.Click, Sub(ss As MyLocalModItem, ee As EventArgs) ss.Checked = Not ss.Checked
        '圖示按鈕
        Dim BtnOpen As New MyIconButton With {.LogoScale = 1.05, .Logo = Logo.IconButtonOpen, .Tag = sender}
        BtnOpen.ToolTip = "開啟檔案位置"
        ToolTipService.SetPlacement(BtnOpen, Primitives.PlacementMode.Center)
        ToolTipService.SetVerticalOffset(BtnOpen, 30)
        ToolTipService.SetHorizontalOffset(BtnOpen, 2)
        AddHandler BtnOpen.Click, AddressOf Open_Click
        Dim BtnCont As New MyIconButton With {.LogoScale = 1, .Logo = Logo.IconButtonInfo, .Tag = sender}
        BtnCont.ToolTip = "詳情"
        ToolTipService.SetPlacement(BtnCont, Primitives.PlacementMode.Center)
        ToolTipService.SetVerticalOffset(BtnCont, 30)
        ToolTipService.SetHorizontalOffset(BtnCont, 2)
        AddHandler BtnCont.Click, AddressOf Info_Click
        AddHandler sender.MouseRightButtonUp, AddressOf Info_Click
        Dim BtnDelete As New MyIconButton With {.LogoScale = 1, .Logo = Logo.IconButtonDelete, .Tag = sender}
        BtnDelete.ToolTip = "刪除"
        ToolTipService.SetPlacement(BtnDelete, Primitives.PlacementMode.Center)
        ToolTipService.SetVerticalOffset(BtnDelete, 30)
        ToolTipService.SetHorizontalOffset(BtnDelete, 2)
        AddHandler BtnDelete.Click, AddressOf Delete_Click
        Dim BtnED As New MyIconButton With {.LogoScale = 1, .Logo = If(sender.Entry.IsEnabled, Logo.IconButtonStop, Logo.IconButtonCheck), .Tag = sender}
        BtnED.ToolTip = If(sender.Entry.IsEnabled, "停用", "啟用")
        ToolTipService.SetPlacement(BtnED, Primitives.PlacementMode.Center)
        ToolTipService.SetVerticalOffset(BtnED, 30)
        ToolTipService.SetHorizontalOffset(BtnED, 2)
        AddHandler BtnED.Click, AddressOf ED_Click
        sender.Buttons = {BtnCont, BtnOpen, BtnED, BtnDelete}
    End Sub

    ''' <summary>
    ''' 重新整理整個 UI。
    ''' </summary>
    Public Sub RefreshUI()
        If PanList Is Nothing Then Return
        Dim ShowingMods = If(IsSearching, SearchResult, If(LocalResourceLoader.Output, New List(Of LocalResourceFile))).Where(Function(m) CanPassFilter(m)).ToList
        '重新列出列表
        AniControlEnabled += 1
        If ShowingMods.Any() Then
            PanList.Visibility = Visibility.Visible
            PanList.Children.Clear()
            For Each TargetMod In ShowingMods
                Dim Item As MyLocalModItem = Nothing
                If Not ModItems.TryGetValue(TargetMod.EnabledName, Item) Then Continue For
                Item.Checked = SelectedMods.Contains(TargetMod.EnabledName) '更新選中狀態
                PanList.Children.Add(Item)
            Next
        Else
            PanList.Visibility = Visibility.Collapsed
        End If
        AniControlEnabled -= 1
        SelectedMods = SelectedMods.Where(Function(m) ShowingMods.Any(Function(s) s.EnabledName = m)).ToList '取消選中已經不顯示的 Mod
        RefreshBars()
    End Sub

    ''' <summary>
    ''' 重新整理頂欄和底欄顯示。
    ''' </summary>
    Public Sub RefreshBars()

        '-----------------
        ' 頂部欄
        '-----------------

        '計數
        Dim AnyCount As Integer = 0
        Dim EnabledCount As Integer = 0
        Dim UpdateCount As Integer = 0
        For Each ModItem In If(IsSearching, SearchResult, If(LocalResourceLoader.Output, New List(Of LocalResourceFile)))
            AnyCount += 1
            If ModItem.HasUpdate Then UpdateCount += 1
            If ModItem.IsEnabled Then EnabledCount += 1
        Next
        Dim DisabledCount As Integer = AnyCount - EnabledCount
        '顯示
        BtnFilterAll.Text = If(IsSearching, "搜尋結果", "全部") & $" ({AnyCount})"
        BtnFilterCanUpdate.Text = $"可更新 ({UpdateCount})"
        BtnFilterCanUpdate.Visibility = If(Filter = FilterType.CanUpdate OrElse UpdateCount > 0, Visibility.Visible, Visibility.Collapsed)
        BtnFilterEnabled.Text = $"啟用 ({EnabledCount})"
        BtnFilterEnabled.Visibility = If(Filter = FilterType.Enabled OrElse (EnabledCount > 0 AndAlso EnabledCount < AnyCount), Visibility.Visible, Visibility.Collapsed)
        BtnFilterDisabled.Text = $"停用 ({DisabledCount})"
        BtnFilterDisabled.Visibility = If(Filter = FilterType.Disabled OrElse DisabledCount > 0, Visibility.Visible, Visibility.Collapsed)

        '-----------------
        ' 底部欄
        '-----------------

        '計數
        Dim NewCount As Integer = SelectedMods.Count
        Dim Selected = NewCount > 0
        If Selected Then LabSelect.Text = $"已選擇 {NewCount} 個檔案" '取消所有選擇時不更新數字
        '按鈕可用性
        If Selected Then
            Dim HasUpdate As Boolean = False
            Dim HasEnabled As Boolean = False
            Dim HasDisabled As Boolean = False
            For Each ModEntity In LocalResourceLoader.Output
                If Not SelectedMods.Contains(ModEntity.EnabledName) Then Continue For
                If ModEntity.HasUpdate Then HasUpdate = True
                If ModEntity.IsEnabled Then HasEnabled = True
                If Not ModEntity.IsEnabled Then HasDisabled = True
            Next
            BtnSelectDisable.IsEnabled = HasEnabled
            BtnSelectEnable.IsEnabled = HasDisabled
            BtnSelectUpdate.IsEnabled = HasUpdate
        End If
        '更新顯示狀態
        If AniControlEnabled = 0 Then
            PanListBack.Margin = New Thickness(0, 0, 0, If(Selected, 95, 15))
            If Selected Then
                '僅在數量增加時播放出現/跳躍動畫
                If BottomBarShownCount >= NewCount Then
                    BottomBarShownCount = NewCount
                    Return
                Else
                    BottomBarShownCount = NewCount
                End If
                '出現/跳躍動畫
                CardSelect.Visibility = Visibility.Visible
                AniStart({
                    AaOpacity(CardSelect, 1 - CardSelect.Opacity, 60),
                    AaTranslateY(CardSelect, -27 - TransSelect.Y, 120, Ease:=New AniEaseOutFluent(AniEasePower.Weak)),
                    AaTranslateY(CardSelect, 3, 150, 120, Ease:=New AniEaseInoutFluent(AniEasePower.Weak)),
                    AaTranslateY(CardSelect, -1, 90, 270, Ease:=New AniEaseInoutFluent(AniEasePower.Weak))
                }, "Mod Sidebar")
            Else
                '不重複播放隱藏動畫
                If BottomBarShownCount = 0 Then Return
                BottomBarShownCount = 0
                '隱藏動畫
                AniStart({
                    AaOpacity(CardSelect, -CardSelect.Opacity, 90),
                    AaTranslateY(CardSelect, -10 - TransSelect.Y, 90, Ease:=New AniEaseInFluent(AniEasePower.Weak)),
                    AaCode(Sub() CardSelect.Visibility = Visibility.Collapsed, After:=True)
                }, "Mod Sidebar")
            End If
        Else
            AniStop("Mod Sidebar")
            BottomBarShownCount = NewCount
            If Selected Then
                CardSelect.Visibility = Visibility.Visible
                CardSelect.Opacity = 1
                TransSelect.Y = -25
            Else
                CardSelect.Visibility = Visibility.Collapsed
                CardSelect.Opacity = 0
                TransSelect.Y = -10
            End If
        End If
    End Sub
    Private BottomBarShownCount As Integer = 0

#End Region

#Region "管理"

    ''' <summary>
    ''' 開啟 Mods 資料夾。
    ''' </summary>
    Private Sub BtnManageOpen_Click(sender As Object, e As EventArgs) Handles BtnManageOpen.Click, BtnHintOpen.Click
        Try
            DirectoryUtils.Create(PageInstanceLeft.Instance.PathIndie & "mods\")
            OpenExplorer(PageInstanceLeft.Instance.PathIndie & "mods\")
        Catch ex As Exception
            Logger.Error(ex, "開啟 Mods 資料夾失敗", LogBehavior.Alert)
        End Try
    End Sub

    ''' <summary>
    ''' 全選。
    ''' </summary>
    Private Sub BtnManageSelectAll_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnManageSelectAll.Click
        ChangeAllSelected(SelectedMods.Count < PanList.Children.Count)
    End Sub

    ''' <summary>
    ''' 安裝 Mod。
    ''' </summary>
    Private Sub BtnManageInstall_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnManageInstall.Click, BtnHintInstall.Click
        Dim FileList = Dialogs.SelectFile("選擇要安裝的 Mod", True, filter:={({"jar", "litemod", "disabled", "old"}, "Mod 檔案")})
        If Not FileList.Any Then Return
        InstallMods(FileList)
    End Sub
    ''' <summary>
    ''' 嘗試安裝 Mod。
    ''' 返回輸入的檔案是否為一個 Mod 檔案，僅用於判斷拖拽行為。
    ''' </summary>
    Public Shared Function InstallMods(FilePathList As IEnumerable(Of String)) As Boolean
        Dim Extension As String = FilePathList.First.AfterLast(".").Lower
        '檢查副檔名
        If Not {"jar", "litemod", "disabled", "old"}.Any(Function(t) t = Extension) Then Return False
        Logger.Info("檔案為 jar/litemod 格式，嘗試作為 Mod 安裝")
        '檢查回收站：回收站中的檔案有錯誤的檔名
        If FilePathList.First.Contains(":\$RECYCLE.BIN\") Then
            Hint("請先將檔案從回收站還原，再嘗試安裝！", HintType.Red)
            Return True
        End If
        '獲取並檢查目標版本
        Dim Instance As McInstance = McInstanceSelected
        If FrmMain.PageCurrent = FormMain.PageType.InstanceSetup Then Instance = PageInstanceLeft.Instance
        If FrmMain.PageCurrent = FormMain.PageType.InstanceSelect OrElse Instance Is Nothing OrElse Not Instance.Modable Then
            '正在選擇版本，或當前版本不能安裝 Mod
            Hint("若要安裝 Mod，請先選擇一個可以安裝 Mod 的版本！")
        ElseIf Not (FrmMain.PageCurrent = FormMain.PageType.InstanceSetup AndAlso FrmMain.PageCurrentSub = FormMain.PageSubType.InstanceMod) Then
            '未處於 Mod 管理頁面
            If MyMsgBox($"是否要將這{If(FilePathList.IsSingle, "個", "些")}檔案作為 Mod 安裝到 {Instance.Name}？", "Mod 安裝確認", "確定", "取消") = 1 Then GoTo Install
        Else
            '處於 Mod 管理頁面
Install:
            Try
                For Each ModFile In FilePathList
                    Dim NewFileName = PathUtils.GetLastPart(ModFile).Replace(".disabled", "").Replace(".old", "")
                    If Not NewFileName.Contains(".") Then NewFileName += ".jar" '#4227
                    FileUtils.Copy(ModFile, Instance.PathIndie & "mods\" & NewFileName)
                Next
                If FilePathList.IsSingle Then
                    Hint($"已安裝 {PathUtils.GetLastPart(FilePathList.First).Replace(".disabled", "").Replace(".old", "")}！", HintType.Green)
                Else
                    Hint($"已安裝 {FilePathList.Count} 個 Mod！", HintType.Green)
                End If
                '重新整理列表
                If FrmMain.PageCurrent = FormMain.PageType.InstanceSetup AndAlso FrmMain.PageCurrentSub = FormMain.PageSubType.InstanceMod Then
                    LoaderFolderRun(LocalResourceLoader, Instance.PathIndie & "mods\", LoaderFolderRunType.ForceRun)
                End If
            Catch ex As Exception
                Logger.Error(ex, "複製 Mod 檔案失敗", LogBehavior.Alert)
            End Try
        End If
        Return True
    End Function

    ''' <summary>
    ''' 下載 Mod。
    ''' </summary>
    Private Sub BtnManageDownload_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnManageDownload.Click, BtnHintDownload.Click
        '預設置當前版本和搜尋框內容
        PageResource.TargetInstance = PageInstanceLeft.Instance
        PageResource.TargetName = SearchBox.Text
        FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadMod)
    End Sub

#End Region

#Region "選擇"

    '選擇的 Mod 的路徑（不含 .disabled 和 .old）
    Public SelectedMods As New List(Of String)

    '單項切換選擇狀態
    Public Sub CheckChanged(sender As MyLocalModItem, e As RouteEventArgs)
        If AniControlEnabled <> 0 Then Return
        '更新選擇了的內容
        Dim SelectedKey As String = sender.Entry.EnabledName
        If sender.Checked Then
            If Not SelectedMods.Contains(SelectedKey) Then SelectedMods.Add(SelectedKey)
        Else
            SelectedMods.Remove(SelectedKey)
        End If
        RefreshBars()
    End Sub

    '切換所有項的選擇狀態
    Private Sub ChangeAllSelected(Value As Boolean)
        AniControlEnabled += 1
        SelectedMods.Clear()
        For Each Item As MyLocalModItem In ModItems.Values
            '#4992，Mod 從過濾器看可能不應在列表中，但因為剛切換狀態所以依然保留在列表中，所以應該從列表 UI 判斷，而非從過濾器判斷
            Dim ShouldSelected As Boolean = Value AndAlso PanList.Children.Contains(Item)
            Item.Checked = ShouldSelected
            If ShouldSelected Then SelectedMods.Add(Item.Entry.EnabledName)
        Next
        AniControlEnabled -= 1
        RefreshBars()
    End Sub
    Private Sub UnselectedAllWithAnimation() Handles Load.StateChanged, Me.PageExit
        Dim CacheAniControlEnabled = AniControlEnabled
        AniControlEnabled = 0
        ChangeAllSelected(False)
        AniControlEnabled += CacheAniControlEnabled
    End Sub
    Private Sub FrmMain_KeyDown(sender As Object, e As KeyEventArgs) '監聽自己的事件的話進入頁面後不點選右側控制元件就沒辦法監聽到事件 (#4311)
        If FrmMain.PageRight IsNot Me Then Return
        If My.Computer.Keyboard.CtrlKeyDown AndAlso e.Key = Key.A Then ChangeAllSelected(True)
    End Sub
    Private Sub SearchBox_PreviewKeyDown(sender As Object, e As KeyEventArgs) Handles SearchBox.PreviewKeyDown
        'Ctrl + A 會被搜尋框捕獲，導致無法全選，所以在按下 Ctrl + A 時轉移焦點以便捕獲
        If SearchBox.Text.Any Then Return
        If My.Computer.Keyboard.CtrlKeyDown AndAlso e.Key = Key.A Then PanBack.Focus()
    End Sub

#End Region

#Region "篩選"

    Private _Filter As FilterType = FilterType.All
    Public Property Filter As FilterType
        Get
            Return _Filter
        End Get
        Set(value As FilterType)
            If _Filter = value Then Return
            _Filter = value
            Select Case value
                Case FilterType.All
                    BtnFilterAll.Checked = True
                Case FilterType.Enabled
                    BtnFilterEnabled.Checked = True
                Case FilterType.Disabled
                    BtnFilterDisabled.Checked = True
                Case Else
                    BtnFilterCanUpdate.Checked = True
            End Select
            RefreshUI()
        End Set
    End Property
    Public Enum FilterType As Integer
        All = 0
        Enabled = 1
        Disabled = 2
        CanUpdate = 3
    End Enum

    ''' <summary>
    ''' 檢查該 Mod 項是否符合當前篩選的類別。
    ''' </summary>
    Private Function CanPassFilter(CheckingMod As LocalResourceFile) As Boolean
        Select Case Filter
            Case FilterType.All
                Return True
            Case FilterType.Enabled
                Return CheckingMod.IsEnabled
            Case FilterType.Disabled
                Return Not CheckingMod.IsEnabled
            Case FilterType.CanUpdate
                Return CheckingMod.HasUpdate
            Case Else
                Return False
        End Select
    End Function

    '點選篩選項觸發的改變
    Private Sub ChangeFilter(sender As MyRadioButton, raiseByMouse As Boolean) Handles BtnFilterAll.Check, BtnFilterCanUpdate.Check, BtnFilterDisabled.Check, BtnFilterEnabled.Check
        Filter = sender.Tag
        RefreshUI()
    End Sub

#End Region

#Region "下邊欄"

    '啟用 / 停用
    Private Sub BtnSelectED_Click(sender As MyIconTextButton, e As RouteEventArgs) Handles BtnSelectEnable.Click, BtnSelectDisable.Click
        EDMods(LocalResourceLoader.Output.Where(Function(m) SelectedMods.Contains(m.EnabledName)),
               Not sender.Equals(BtnSelectDisable))
        ChangeAllSelected(False)
    End Sub
    Private Sub EDMods(ModList As IEnumerable(Of LocalResourceFile), IsEnable As Boolean)
        Dim IsSuccessful As Boolean = True
        For Each ModE In ModList.ToList
            Dim ModEntity = ModE '僅用於去除迭代變數無法修改的限制
            Dim NewPath As String = Nothing
            If ModEntity.IsEnabled AndAlso Not IsEnable Then
                '停用
                NewPath = PathUtils.RemoveExtendedPrefix(ModEntity.File.FullName) & If(FileUtils.Exists(ModEntity.File.FullName & ".old"), ".old", ".disabled")
            ElseIf Not ModEntity.IsEnabled AndAlso IsEnable Then
                '啟用
                NewPath = ModEntity.EnabledFullName
            Else
                Continue For
            End If
            '重新命名
            Try
                If FileUtils.Exists(NewPath) Then
                    If FileUtils.Exists(ModEntity.File.FullName) Then
                        '同時存在兩個名稱的 Mod
                        If CryptographyUtils.ComputeFileHash(ModEntity.File.FullName) <> CryptographyUtils.ComputeFileHash(NewPath) Then
                            MyMsgBox($"目前同時存在啟用和停用的兩個 Mod 檔案：{vbCrLf} - {PathUtils.GetLastPart(NewPath)}{vbCrLf} - {ModEntity.File.Name}{vbCrLf}{vbCrLf}注意，這兩個檔案的內容並不相同。{vbCrLf}在手動刪除或重新命名其中一個檔案後，才能繼續操作。", "存在檔案衝突")
                            Continue For
                        End If
                    Else
                        '已經重新命名過了
                        Logger.Warn("Mod 的狀態已被切換")
                        Continue For
                    End If
                End If
                FileUtils.Delete(NewPath)
                FileUtils.Move(ModEntity.File.FullName, NewPath)
            Catch ex As FileNotFoundException
                Logger.Error(ex, $"未找到需要重新命名的 Mod（{If(ModEntity.File.FullName, "null")}）")
                ReloadModList(True)
                Return
            Catch ex As Exception
                Logger.Warn(ex, $"重新命名 Mod 失敗（{If(ModEntity.File.FullName, "null")}）")
                IsSuccessful = False
            End Try
            '更改 Loader 中的列表
            Dim NewModEntity As New LocalResourceFile(NewPath)
            NewModEntity.FromJson(ModEntity.ToJson)
            If LocalResourceLoader.Output.Contains(ModEntity) Then
                Dim IndexOfLoader As Integer = LocalResourceLoader.Output.IndexOf(ModEntity)
                LocalResourceLoader.Output.RemoveAt(IndexOfLoader)
                LocalResourceLoader.Output.Insert(IndexOfLoader, NewModEntity)
            End If
            If SearchResult IsNot Nothing AndAlso SearchResult.Contains(ModEntity) Then '#4862
                Dim IndexOfResult As Integer = SearchResult.IndexOf(ModEntity)
                SearchResult.Remove(ModEntity)
                SearchResult.Insert(IndexOfResult, NewModEntity)
            End If
            '更改 UI 中的列表
            Dim NewItem As MyLocalModItem = McModListItem(NewModEntity)
            ModItems(ModEntity.EnabledName) = NewItem
            Dim IndexOfUi As Integer = PanList.Children.IndexOf(PanList.Children.OfType(Of MyLocalModItem).FirstOrDefault(Function(i) i.Entry Is ModEntity))
            If IndexOfUi = -1 Then Continue For '因為未知原因 Mod 的狀態已經切換完了
            PanList.Children.RemoveAt(IndexOfUi)
            PanList.Children.Insert(IndexOfUi, NewItem)
            NewItem.UpdateLayout() '#7861
        Next
        If IsSuccessful Then
            RefreshBars()
        Else
            Hint("由於檔案被佔用，Mod 的狀態切換失敗，請嘗試關閉正在執行的遊戲後再試！", HintType.Red)
            ReloadModList(True)
        End If
        LoaderRun(LoaderFolderRunType.UpdateOnly)
    End Sub

    '更新
    Private Sub BtnSelectUpdate_Click() Handles BtnSelectUpdate.Click
        Dim UpdateList As List(Of LocalResourceFile) = LocalResourceLoader.Output.Where(Function(m) SelectedMods.Contains(m.EnabledName) AndAlso m.HasUpdate).ToList()
        If Not UpdateList.Any() Then Return
        UpdateMods(UpdateList)
        ChangeAllSelected(False)
    End Sub
    ''' <summary>
    ''' 記錄正在進行 Mod 更新的 mods 資料夾路徑。
    ''' </summary>
    Public Shared UpdatingInstanceModFolders As New List(Of String)
    Public Sub UpdateMods(ModList As IEnumerable(Of LocalResourceFile))
        '更新前警告
        If Not Settings.Get(Of Boolean)("HintUpdateMod") OrElse ModList.Count >= 15 Then
            If MyMsgBox($"新版本 Mod 可能不相容舊存檔或者其他 Mod，這可能導致遊戲崩潰，甚至永久損壞存檔！{vbCrLf}如果你在遊玩整合包，請千萬不要自行更新 Mod！{vbCrLf}{vbCrLf}在更新前，請先備份存檔，並檢查 Mod 的更新日誌。{vbCrLf}如果更新後出現問題，你也可以在回收站找回更新前的 Mod。", "Mod 更新警告", "我已瞭解風險，繼續更新", "取消", IsWarn:=True) = 1 Then
                Settings.Set("HintUpdateMod", True)
            Else
                Return
            End If
        End If
        Try
            '構造下載資訊
            ModList = ModList.ToList() '防止重新整理影響迭代器
            Dim FileList As New List(Of NetFile)
            Dim FileCopyList As New Dictionary(Of String, String)
            For Each Entry As LocalResourceFile In ModList
                Dim File As ResourceVersion = Entry.UpdateFile
                If Not File.DownloadAvailable Then Continue For
                '確認更新後的檔名
                Dim CurrentReplaceName = Entry.ProjectVersion.FileName.Replace(".jar", "").Replace(".old", "").Replace(".disabled", "")
                Dim NewestReplaceName = Entry.UpdateFile.FileName.Replace(".jar", "").Replace(".old", "").Replace(".disabled", "")
                Dim CurrentSegs = CurrentReplaceName.Split("-"c).ToList()
                Dim NewestSegs = NewestReplaceName.Split("-"c).ToList()
                Dim Shortened As Boolean = False
                Do While True '移除前導相同部分（不能移除所有相同項，這會導致例如 1.2-forge-2 和 1.3-forge-3 中間的 forge 被去掉，導致嘗試替換 1.2-2）
                    If Not CurrentSegs.Any() OrElse Not NewestSegs.Any() Then Exit Do
                    If CurrentSegs.First <> NewestSegs.First Then Exit Do
                    CurrentSegs.RemoveAt(0)
                    NewestSegs.RemoveAt(0)
                    Shortened = True
                Loop
                Do While True '移除後導相同部分
                    If Not CurrentSegs.Any() OrElse Not NewestSegs.Any() Then Exit Do
                    If CurrentSegs.Last <> NewestSegs.Last Then Exit Do
                    CurrentSegs.RemoveAt(CurrentSegs.Count - 1)
                    NewestSegs.RemoveAt(NewestSegs.Count - 1)
                    Shortened = True
                Loop
                If Shortened AndAlso CurrentSegs.Any() AndAlso NewestSegs.Any() Then
                    CurrentReplaceName = CurrentSegs.Join("-")
                    NewestReplaceName = NewestSegs.Join("-")
                End If
                '新增到下載列表
                Dim TempAddress As String = PathTemp & "mods\" & Entry.File.Name.Replace(CurrentReplaceName, NewestReplaceName) '需要下載到 mods 資料夾，以便重複檔案檢查時識別
                Dim RealAddress As String = Path.Combine(PathUtils.RemoveLastPart(Entry.File.FullName), Entry.File.Name.Replace(CurrentReplaceName, NewestReplaceName))
                FileList.Add(File.ToNetFile(TempAddress, ResourceVersion.DownloadReason.Update, PageInstanceLeft.Instance.Version.VanillaName, PageInstanceLeft.Instance.Version.ModLoaders))
                FileCopyList(TempAddress) = RealAddress
            Next
            '構造載入器
            Dim InstallLoaders As New List(Of LoaderBase)
            Dim FinishedFileNames As New List(Of String)
            InstallLoaders.Add(New LoaderDownload("下載新版 Mod 檔案", FileList) With {.ProgressWeight = ModList.Count * 1.5}) '每個 Mod 需要 1.5s
            InstallLoaders.Add(New LoaderTask(Of Integer, Integer)("替換舊版 Mod 檔案",
            Sub()
                Try
                    For Each Entry As LocalResourceFile In ModList
                        If FileUtils.Exists(Entry.File.FullName) Then
                            FileUtils.Delete(Entry.File.FullName, True)
                        Else
                            Logger.Warn($"未找到更新前的 Mod 檔案，跳過對它的刪除：{Entry.File.FullName}")
                        End If
                    Next
                    For Each Entry As KeyValuePair(Of String, String) In FileCopyList
                        If FileUtils.Exists(Entry.Value) Then
                            Logger.Warn($"更新後的 Mod 檔案已存在，將會把它放入回收站：{Entry.Value}")
                            FileUtils.Delete(Entry.Value, True)
                        End If
                        If DirectoryUtils.Exists(PathUtils.RemoveLastPart(Entry.Value)) Then
                            FileUtils.Move(Entry.Key, Entry.Value)
                            FinishedFileNames.Add(PathUtils.GetLastPart(Entry.Value))
                        Else
                            Logger.Warn($"更新後的目標資料夾已被刪除：{Entry.Value}")
                        End If
                    Next
                Catch ex As OperationCanceledException
                    Logger.Warn(ex, "替換舊版 Mod 檔案時被主動取消")
                End Try
            End Sub))
            '結束處理
            Dim Loader As New LoaderCombo(Of IEnumerable(Of LocalResourceFile))("Mod 更新：" & PageInstanceLeft.Instance.Name, InstallLoaders)
            Dim PathMods As String = PageInstanceLeft.Instance.PathIndie & "mods\"
            Loader.OnStateChanged =
            Sub()
                '結果提示
                Select Case Loader.State
                    Case LoadState.Finished
                        Select Case FinishedFileNames.Count
                            Case 0 '一般是由於 Mod 檔案被佔用，然後玩家主動取消
                                Logger.Info($"沒有 Mod 被成功更新")
                            Case 1
                                Hint($"已成功更新 {FinishedFileNames.Single}！", HintType.Green)
                            Case Else
                                Hint($"已成功更新 {FinishedFileNames.Count} 個 Mod！", HintType.Green)
                        End Select
                    Case LoadState.Failed
                        Hint("Mod 更新失敗：" & Loader.Error.GetDisplay(False), HintType.Red)
                    Case LoadState.Interrupted
                        Hint("Mod 更新已中止！", HintType.Blue)
                    Case Else
                        Return
                End Select
                Logger.Info($"已從正在進行 Mod 更新的資料夾列表移除：{PathMods}")
                UpdatingInstanceModFolders.Remove(PathMods)
                '清理快取
                RunInNewThread(
                Sub()
                    Try
                        For Each TempFile In FileCopyList.Keys
                            FileUtils.Delete(TempFile)
                        Next
                    Catch ex As Exception
                        Logger.Warn(ex, "清理 Mod 更新快取失敗")
                    End Try
                End Sub, "Clean Mod Update Cache", ThreadPriority.BelowNormal)
            End Sub
            '啟動載入器
            Logger.Info($"開始更新 {ModList.Count} 個 Mod：{PathMods}")
            UpdatingInstanceModFolders.Add(PathMods)
            Loader.Start()
            LoaderTaskbarAdd(Loader)
            FrmMain.BtnExtraDownload.ShowRefresh()
            FrmMain.BtnExtraDownload.Ribble()
            ReloadModList(True)
        Catch ex As Exception
            Logger.Warn(ex, "初始化 Mod 更新失敗")
        End Try
    End Sub

    '刪除
    Private Sub BtnSelectDelete_Click() Handles BtnSelectDelete.Click
        DeleteMods(LocalResourceLoader.Output.Where(Function(m) SelectedMods.Contains(m.EnabledName)))
        ChangeAllSelected(False)
    End Sub
    Private Sub DeleteMods(ModsToDelete As IEnumerable(Of LocalResourceFile))
        Try
            Dim IsSuccessful As Boolean = True
            Dim IsShiftPressed As Boolean = My.Computer.Keyboard.ShiftKeyDown
            '確認需要刪除的檔案
            Dim ModList = ModsToDelete.SelectMany(
            Function(Target As LocalResourceFile)
                If Target.IsEnabled Then
                    Return {Target.File.FullName, Target.File.FullName & If(FileUtils.Exists(Target.File.FullName & ".old"), ".old", ".disabled")}
                Else
                    Return {Target.File.FullName, Target.EnabledFullName}
                End If
            End Function).Distinct.Where(Function(m) FileUtils.Exists(m)).Select(Function(m) New LocalResourceFile(m)).ToList()
            '實際刪除檔案
            For Each ModEntity In ModList
                '刪除
                Try
                    FileUtils.Delete(ModEntity.File.FullName, Not IsShiftPressed)
                Catch ex As OperationCanceledException
                    Logger.Warn(ex, "刪除 Mod 被主動取消")
                    ReloadModList(True)
                    Return
                Catch ex As Exception
                    Logger.Error(ex, $"刪除 Mod 失敗（{ModEntity.File.FullName}）", LogBehavior.Alert)
                    IsSuccessful = False
                End Try
                '取消選中
                SelectedMods.Remove(ModEntity.EnabledName)
                '更改 Loader 和 UI 中的列表
                LocalResourceLoader.Output.Remove(ModEntity)
                SearchResult?.Remove(ModEntity)
                ModItems.Remove(ModEntity.EnabledName)
                Dim IndexOfUi As Integer = PanList.Children.IndexOf(PanList.Children.OfType(Of MyLocalModItem).FirstOrDefault(Function(i) i.Entry.Equals(ModEntity)))
                If IndexOfUi >= 0 Then PanList.Children.RemoveAt(IndexOfUi)
            Next
            RefreshBars()
            If Not IsSuccessful Then
                Hint("由於檔案被佔用，Mod 刪除失敗，請嘗試關閉正在執行的遊戲後再試！", HintType.Red)
                ReloadModList(True)
            ElseIf PanList.Children.Count = 0 Then
                ReloadModList(True) '刪除了全部檔案
            Else
                RefreshBars()
            End If
            '顯示結果提示
            If Not IsSuccessful Then Return
            If ModList.IsSingle Then
                Hint($"已刪除 {ModList.Single.File.Name}！", HintType.Green)
            Else
                Hint($"已刪除 {ModList.Count} 個檔案！", HintType.Green)
            End If
        Catch ex As OperationCanceledException
            Logger.Warn(ex, "刪除 Mod 被主動取消")
            ReloadModList(True)
        Catch ex As Exception
            Logger.Error(ex, "刪除 Mod 出現未知錯誤")
            ReloadModList(True)
        End Try
        LoaderRun(LoaderFolderRunType.UpdateOnly)
    End Sub

    '取消選擇
    Private Sub BtnSelectCancel_Click() Handles BtnSelectCancel.Click
        ChangeAllSelected(False)
    End Sub

#End Region

#Region "單個 Mod 項"

    '詳情
    Public Sub Info_Click(sender As Object, e As EventArgs)
        Try

            Dim ModEntry As LocalResourceFile = CType(If(TypeOf sender Is MyIconButton, sender.Tag, sender), MyLocalModItem).Entry
            '載入失敗資訊
            If ModEntry.Project IsNot Nothing Then
                '跳轉到 Mod 下載頁面
                FrmMain.PageChange(New FormMain.PageStackData With {.Page = FormMain.PageType.ResourceDetail,
                    .Additional = {ModEntry.Project, New List(Of String), PageInstanceLeft.Instance.Version.VanillaName, PageInstanceLeft.Instance.Version.ModLoaders, ResourceTypes.Mod}})
            Else
                '獲取資訊
                Dim ContentLines As New List(Of String)
                If ModEntry.Description IsNot Nothing Then ContentLines.Add(ModEntry.Description & vbCrLf)
                ContentLines.Add("檔案：" & ModEntry.File.Name & "（" & FormatFileSize(ModEntry.File.Length) & "）")
                If ModEntry.Version IsNot Nothing Then ContentLines.Add("版本：" & ModEntry.Version)
                Dim DebugInfo As New List(Of String)
                If DebugInfo.Any Then
                    ContentLines.Add("")
                    ContentLines.AddRange(DebugInfo)
                End If
                '獲取用於搜尋的 Mod 名稱
                Dim ModOriginalName As String = ModEntry.Display.Replace(" ", "+")
                Dim ModSearchName As String = ModOriginalName.Substring(0, 1)
                For i = 1 To ModOriginalName.Count - 1
                    Dim IsLastLower As Boolean = ModOriginalName(i - 1).ToString.Lower.Equals(ModOriginalName(i - 1).ToString)
                    Dim IsCurrentLower As Boolean = ModOriginalName(i).ToString.Lower.Equals(ModOriginalName(i).ToString)
                    If IsLastLower AndAlso Not IsCurrentLower Then
                        '上一個字母為小寫，這一個字母為大寫
                        ModSearchName += "+"
                    End If
                    ModSearchName += ModOriginalName(i)
                Next
                ModSearchName = ModSearchName.Replace("++", "+").Replace("pti+Fine", "ptiFine")
                '百科搜尋連結
                If MyMsgBox(ContentLines.Join(vbCrLf), ModEntry.Display, "百科搜尋", "返回") = 1 Then
                    OpenWebsite("https://www.mcmod.cn/s?key=" & ModSearchName & "&site=all&filter=0")
                End If
            End If
        Catch ex As Exception
            Logger.Error(ex, "獲取 Mod 詳情失敗")
        End Try
    End Sub
    '開啟檔案所在的位置
    Public Sub Open_Click(sender As MyIconButton, e As EventArgs)
        Try
            Dim ListItem As MyLocalModItem = sender.Tag
            OpenExplorer(ListItem.Entry.File.FullName)
        Catch ex As Exception
            Logger.Error(ex, "開啟 Mod 檔案位置失敗")
        End Try
    End Sub
    '刪除
    Public Sub Delete_Click(sender As MyIconButton, e As EventArgs)
        Dim ListItem As MyLocalModItem = sender.Tag
        DeleteMods({ListItem.Entry})
    End Sub
    '啟用 / 停用
    Public Sub ED_Click(sender As MyIconButton, e As EventArgs)
        Dim ListItem As MyLocalModItem = sender.Tag
        EDMods({ListItem.Entry}, Not ListItem.Entry.IsEnabled)
    End Sub

#End Region

#Region "搜尋"

    Public ReadOnly Property IsSearching As Boolean
        Get
            Return Not String.IsNullOrWhiteSpace(SearchBox.Text)
        End Get
    End Property
    Private SearchResult As List(Of LocalResourceFile)
    Public Sub SearchRun() Handles SearchBox.TextChanged
        If IsSearching Then
            '構造請求
            Dim QueryList As New List(Of SearchEntry(Of LocalResourceFile))
            For Each Entry As LocalResourceFile In LocalResourceLoader.Output
                Dim SearchSources As New List(Of SearchSource)
                SearchSources.Add(New SearchSource(Entry.Display, 1))
                SearchSources.Add(New SearchSource(Entry.File.Name, 1))
                If Entry.Version IsNot Nothing Then
                    SearchSources.Add(New SearchSource(Entry.Version, 0.2))
                End If
                If Entry.Description IsNot Nothing AndAlso Entry.Description <> "" Then
                    SearchSources.Add(New SearchSource(Entry.Description, 0.4))
                End If
                If Entry.Project IsNot Nothing Then
                    If Entry.Project.RawName <> Entry.Display Then SearchSources.Add(New SearchSource(Entry.Project.RawName, 1))
                    If Entry.Project.TranslatedName <> Entry.Project.RawName Then SearchSources.Add(New SearchSource(Entry.Project.TranslatedName, 1))
                    If Entry.Project.Description <> Entry.Description Then SearchSources.Add(New SearchSource(Entry.Project.Description, 0.4))
                    SearchSources.Add(New SearchSource(String.Join("", Entry.Project.Tags), 0.2))
                End If
                QueryList.Add(New SearchEntry(Of LocalResourceFile) With {.Item = Entry, .SearchSource = SearchSources})
            Next
            '進行搜尋
            SearchResult = Search(QueryList, SearchBox.Text, MaxBlurCount:=6, MinBlurSimilarity:=0.35).Select(Function(r) r.Item).ToList
        End If
        RefreshUI()
    End Sub

#End Region

End Class

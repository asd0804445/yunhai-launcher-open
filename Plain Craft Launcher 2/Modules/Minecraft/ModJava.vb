Public Module ModJava
    Public JavaListCacheVersion As Integer = 7

    ''' <summary>
    ''' 目前所有可用的 Java。
    ''' </summary>
    Public JavaList As New List(Of JavaEntry)

    Public Class JavaEntry

        '路徑
        ''' <summary>
        ''' java.exe 檔案的完整路徑。
        ''' </summary>
        Public ReadOnly Property PathJava As String
            Get
                Return PathFolder & "java.exe"
            End Get
        End Property
        ''' <summary>
        ''' java.exe 檔案所在資料夾的路徑，以 \ 結尾。
        ''' </summary>
        Public PathFolder As String
        ''' <summary>
        ''' 是否為使用者手動匯入的 Java。
        ''' </summary>
        Public IsUserImport As Boolean

        '版本資訊
        ''' <summary>
        ''' Java 的詳細版本。若不足 4 位會在前方補 1，例如 1.16.0.1。
        ''' 其大版本號為 Minor。
        ''' </summary>
        Public Version As Version
        ''' <summary>
        ''' Java 的大版本號。
        ''' </summary>
        Public ReadOnly Property MajorVersion As Integer
            Get
                Return Version.Minor
            End Get
        End Property
        ''' <summary>
        ''' 是否為 Java Runtime Environment。
        ''' </summary>
        Public IsJre As Boolean
        ''' <summary>
        ''' 是否為 64 位 Java。
        ''' </summary>
        Public Is64Bit As Boolean
        ''' <summary>
        ''' 是否已設定環境變數。
        ''' </summary>
        Public ReadOnly Property HasEnvironment As Boolean
            Get
                If PathFolder Is Nothing OrElse PathEnv Is Nothing Then Return False
                Return PathEnv.Replace("\", "").Replace("/", "").ContainsIgnoreCase(PathFolder.Replace("\", ""))
            End Get
        End Property

        '序列化
        Public Function ToJson() As JObject
            Return New JObject({New JProperty("Path", PathFolder), New JProperty("VersionString", Version.ToString), New JProperty("IsJre", IsJre), New JProperty("Is64Bit", Is64Bit), New JProperty("IsUserImport", IsUserImport)})
        End Function
        Public Shared Function FromJson(Data As JObject) As JavaEntry
            Return New JavaEntry(Data("Path"), Data("IsUserImport")) With {.Version = New Version(Data("VersionString")), .IsJre = Data("IsJre"), .Is64Bit = Data("Is64Bit")}
        End Function
        ''' <summary>
        ''' 轉化為使用者友好的字串輸出。
        ''' </summary>
        Public Overrides Function ToString() As String
            Dim VersionString = Version.ToString
            If VersionString.StartsWithF("1.") Then VersionString = VersionString.Substring(2)
            Return If(IsJre, "JRE ", "JDK ") & MajorVersion & " (" & VersionString & ")" & If(Is64Bit, "", "，32 位") & If(IsUserImport, "，手動匯入", "") & "：" & PathFolder
        End Function

        '構造
        ''' <summary>
        ''' 輸入 javaw.exe 檔案所在資料夾的路徑，不限制結尾。
        ''' </summary>
        Public Sub New(Folder As String, IsUserImport As Boolean)
            PathFolder = PathUtils.AddSlashSuffix(PathUtils.ForCompare(Folder))
            Me.IsUserImport = IsUserImport
        End Sub

        '方法
        Private IsChecked As Boolean = False
        ''' <summary>
        ''' 檢查並獲取 Java 詳細資訊。在 Java 存在異常時丟擲錯誤。
        ''' </summary>
        Public Sub Check()
            If IsChecked Then Return
            Dim Output As String = Nothing
            Try
                '確定檔案存在
                If Not FileUtils.Exists(PathJava) Then Throw New FileNotFoundException("未找到 java.exe 檔案", PathJava)
                If {"finalshell", "Paranoia File"}.Any(Function(n) PathJava.ContainsIgnoreCase(n)) Then Throw New Exception("不相容該精簡版 Java") '#2249、#8080
                If FileUtils.Exists(PathFolder & "pdf-bookmark") Then Throw New Exception("不相容 PDF Bookmark 的 Java") '#5326
                IsJre = Not FileUtils.Exists(PathFolder & "javac.exe")
                '執行 -version
                Output = StartProcessAndGetOutput(PathJava, "-version", 15000).Lower
                If Output = "" Then Throw New ApplicationException("嘗試執行該 Java 失敗")
                Logger.Trace($"Java 檢查輸出：{PathJava}{vbCrLf}{Output}")
                If Output.Contains("/lib/ext exists") Then Throw New ApplicationException("無法執行該 Java，請在刪除 Java 資料夾中的 /lib/ext 資料夾後再試")
                If Output.Contains("a fatal error") Then Throw New ApplicationException("無法執行該 Java，該 Java 或系統存在問題")
                '獲取詳細資訊
                Dim VersionString = If(Output.RegexSeek("(?<=version "")[^""]+"), If(Output.RegexSeek("(?<=openjdk )[0-9]+"), "")).Replace("_", ".").Split("-").First
                If VersionString.Split(".").Count > 4 Then VersionString = VersionString.Replace(".0.", ".") '#3493，VersionString = "21.0.2.0.2"
                Do While VersionString.Split(".").Count < 4
                    If VersionString.StartsWithF("1.") Then
                        VersionString = VersionString & ".0"
                    Else
                        VersionString = "1." & VersionString
                    End If
                Loop
                If VersionString = "" Then Throw New ApplicationException($"未找到該 Java 的版本號{If(Output.Length < 500, $"{vbCrLf}輸出為：{vbCrLf}{Output}", "")}")
                Version = New Version(VersionString)
                If Version.Minor = 0 Then
                    Logger.Info($"疑似 X.0.X.X 格式版本號：{Version}")
                    Version = New Version(1, Version.Major, Version.Build, Version.Revision)
                End If
                Is64Bit = Output.Contains("64-bit")
                If Version.Minor <= 4 OrElse Version.Minor >= 100 Then Throw New ApplicationException("分析詳細資訊失敗，獲取的版本為 " & Version.ToString)
                '#3649：在 64 位系統上停用 32 位 Java
                If Not Is64Bit AndAlso Not Is32BitSystem Then Throw New Exception("該 Java 為 32 位版本，請安裝 64 位的 Java")
            Catch ex As ApplicationException
                Throw ex
            Catch ex As ThreadInterruptedException
                Throw ex
            Catch ex As Exception
                Logger.Info($"檢查失敗的 Java 輸出：{If(PathJava, "Nothing")}{vbCrLf}{If(Output, "無程式輸出")}")
                Throw New Exception("檢查 Java 失敗（" & If(PathJava, "Nothing") & "）", ex)
            End Try
            IsChecked = True
        End Sub

    End Class

    ''' <summary>
    ''' Path 環境變數。
    ''' </summary>
    Private ReadOnly Property PathEnv As String
        Get
            If _PathEnv Is Nothing Then _PathEnv = If(Environment.GetEnvironmentVariable("Path"), "")
            Return _PathEnv
        End Get
    End Property
    Private _PathEnv As String = Nothing

    ''' <summary>
    ''' JAVA_HOME 環境變數。
    ''' </summary>
    Private ReadOnly Property PathJavaHome As String
        Get
            If _PathJavaHome Is Nothing Then _PathJavaHome = If(Environment.GetEnvironmentVariable("JAVA_HOME"), "")
            Return _PathJavaHome
        End Get
    End Property
    Private _PathJavaHome As String = Nothing

    ''' <summary>
    ''' 初始化 Java 列表，但除非沒有 Java，否則不進行檢查。
    ''' </summary>
    Public Sub JavaListInit()
        JavaList = New List(Of JavaEntry)
        Try
            If Settings.Get(Of Integer)("CacheJavaListVersion") < JavaListCacheVersion Then
                '不使用快取
                Logger.Info("要求 Java 列表快取更新")
                Settings.Set("CacheJavaListVersion", JavaListCacheVersion)
            Else
                '使用快取
                For Each JsonEntry In GetJson(Settings.Get(Of String)("LaunchArgumentJavaAll"))
                    JavaList.Add(JavaEntry.FromJson(JsonEntry))
                Next
            End If
            If Not JavaList.Any() Then
                Logger.Warn("初始化未找到可用的 Java，將自動觸發搜尋")
                JavaSearchLoader.Start(0)
            Else
                Logger.Info($"快取中有 {JavaList.Count} 個可用的 Java：")
                JavaList.ForEach(Sub(j) Logger.Info($"- {j}"))
            End If
        Catch ex As Exception
            Logger.Error(ex, "初始化 Java 列表失敗")
            Settings.Set("LaunchArgumentJavaAll", "[]")
        End Try
    End Sub

    ''' <summary>
    ''' 防止多個需要 Java 的部分同時要求下載 Java（#3797）。
    ''' </summary>
    Public JavaLock As New Object
    ''' <summary>
    ''' 根據要求返回最適合的 Java，若找不到則返回 Nothing。
    ''' 最小與最大版本在與輸入相同時也會通過。
    ''' 必須在工作執行緒呼叫，且必須包括 SyncLock JavaLock。
    ''' </summary>
    Public Function JavaSelect(CancelException As String, Optional MinVersion As Version = Nothing, Optional MaxVersion As Version = Nothing,
                               Optional GameInstance As McInstance = Nothing) As JavaEntry
        Try
            Dim AllowedJavaList As New List(Of JavaEntry)

            '新增特定的 Java
            Dim JavaPreList As New Dictionary(Of String, Boolean)
            If McFolderSelected.Split("\").Count > 3 AndAlso Not McFolderSelected.Contains("AppData\Roaming") Then
                JavaSearchFolder(PathUtils.AddSlashSuffix(PathUtils.RemoveLastPart(McFolderSelected)), JavaPreList, False, True) 'Minecraft 資料夾的父資料夾（如果不是根目錄或 %APPDATA% 的話）
            End If
            JavaSearchFolder(McFolderSelected, JavaPreList, False, True) 'Minecraft 資料夾
            JavaPreList = JavaPreList.Where(Function(j) Not j.Key.Contains(".minecraft\runtime")).
                ToDictionary(Function(j) j.Key, Function(j) j.Value) '排除官啟自帶 Java（#4286）
            If GameInstance IsNot Nothing Then JavaSearchFolder(GameInstance.PathVersion, JavaPreList, False, True) '所選版本資料夾
            Dim TargetJavaList As New List(Of JavaEntry)
            For Each Entry In JavaPreList
                TargetJavaList.Add(New JavaEntry(Entry.Key, Entry.Value))
            Next

            '檢查特定的 Java
            If TargetJavaList.Any Then
                TargetJavaList = JavaCheckList(TargetJavaList)
                Logger.Info($"檢查後找到 {TargetJavaList.Count} 個特定路徑下的 Java：")
                For Each Java In TargetJavaList
                    Logger.Info($"- {Java}")
                Next
            End If

#Region "新增使用者指定的 Java，儲存到 UserJava 中"

            Dim UserJava As JavaEntry = Nothing

            '獲取版本獨立設定中指定的 Java
            Dim VersionSelect As String = ""
            If GameInstance IsNot Nothing Then
                VersionSelect = Settings.Get(Of String)("VersionArgumentJavaSelect", Instance:=GameInstance)
                If VersionSelect.StartsWithF("{") Then
                    Try
                        UserJava = JavaEntry.FromJson(GetJson(VersionSelect))
                        UserJava.Check()
                    Catch ex As ThreadInterruptedException
                        Throw
                    Catch ex As Exception
                        UserJava = Nothing
                        Settings.Reset("VersionArgumentJavaSelect", Instance:=GameInstance)
                        Logger.Error(ex, "版本獨立設定中指定的 Java 已無法使用，此設定已重置", LogBehavior.Toast)
                    End Try
                End If
            End If

            '獲取全域性設定中指定的 Java
            If UserJava Is Nothing AndAlso VersionSelect <> "" AndAlso Settings.Get(Of String)("LaunchArgumentJavaSelect") <> "" Then
                Try
                    UserJava = JavaEntry.FromJson(GetJson(Settings.Get(Of String)("LaunchArgumentJavaSelect")))
                    UserJava.Check()
                Catch ex As ThreadInterruptedException
                    Throw
                Catch ex As Exception
                    UserJava = Nothing
                    Settings.Reset("LaunchArgumentJavaSelect")
                    Logger.Error(ex, "全域性設定中指定的 Java 已無法使用，此設定已重置", LogBehavior.Toast)
                End Try
            End If

            '新增到特定 Java 列表
            If UserJava IsNot Nothing Then
                Logger.Info($"使用者指定的 Java：{UserJava}")
                TargetJavaList.Add(UserJava)
            End If

#End Region

RetryGet:
            '等待進行中的搜尋結束
            If JavaSearchLoader.State <> LoadState.Finished AndAlso JavaSearchLoader.State <> LoadState.Waiting Then JavaSearchLoader.WaitForExit()
            Select Case JavaSearchLoader.State
                Case LoadState.Failed
                    Throw JavaSearchLoader.Error
                Case LoadState.Interrupted
                    Throw New ThreadInterruptedException("Java 搜尋載入器已中斷")
            End Select

            '生成完整的 Java 列表
            Dim AllJavaList As New List(Of JavaEntry)
            AllJavaList.AddRange(TargetJavaList)
            AllJavaList.AddRange(JavaList)

            '根據選定條件進行過濾
            For Each Java In AllJavaList
                If MinVersion IsNot Nothing AndAlso Java.Version < MinVersion Then Continue For
                If MaxVersion IsNot Nothing AndAlso Java.Version > MaxVersion Then Continue For
                If Java.Is64Bit AndAlso Is32BitSystem Then Continue For
                AllowedJavaList.Add(Java)
            Next

            '若未找到適合的 Java，嘗試觸發搜尋
            If Not AllowedJavaList.Any() AndAlso JavaSearchLoader.State = LoadState.Waiting Then
                Logger.Info("未找到滿足條件的 Java，嘗試進行搜尋")
                JavaSearchLoader.Start(IsForceRestart:=True)
                GoTo RetryGet
            End If

#Region "檢查使用者指定的 Java 是否可用"

            '確保指定的 Java 可用
            If UserJava Is Nothing Then GoTo ExitUserJavaCheck
            If AllowedJavaList.Any(Function(j) j.PathFolder = UserJava.PathFolder) Then
                Logger.Info($"使用使用者指定的 Java：{UserJava.PathFolder}")
                AllowedJavaList = New List(Of JavaEntry) From {UserJava}
                GoTo UserPass
            End If

            '指定的 Java 不可用，彈窗要求選擇
            Logger.Info($"發現使用者指定的不相容 Java：{UserJava}")
            Logger.Info($"目前實際可用的 Java 列表：")
            For Each Java In AllowedJavaList
                Logger.Info($"- {Java}")
            Next
            Dim Requirement As String = ""
            Dim ShowRevision As Boolean = False
            If (MinVersion Is Nothing OrElse MinVersion.Minor = 0) AndAlso (MaxVersion IsNot Nothing AndAlso MaxVersion.Minor < 999) Then
                ShowRevision = MaxVersion.MinorRevision < 999
                Requirement = "最高相容到 Java " & MaxVersion.Minor & If(ShowRevision, "." & MaxVersion.MajorRevision & "." & MaxVersion.MinorRevision, "")
            ElseIf (MinVersion IsNot Nothing AndAlso MinVersion.Minor > 0) AndAlso (MaxVersion Is Nothing OrElse MaxVersion.Minor >= 999) Then
                ShowRevision = MinVersion.MinorRevision > 0 OrElse MinVersion.MajorRevision > 0
                Requirement = "至少需要 Java " & MinVersion.Minor & If(ShowRevision, "." & MinVersion.MajorRevision & "." & MinVersion.MinorRevision, "")
            ElseIf (MinVersion IsNot Nothing AndAlso MinVersion.Minor > 0) AndAlso (MaxVersion IsNot Nothing AndAlso MaxVersion.Minor < 999) Then
                ShowRevision = MinVersion.MinorRevision > 0 OrElse MinVersion.MajorRevision > 0 OrElse MaxVersion.MinorRevision < 999
                Dim Left As String = MinVersion.Minor & If(ShowRevision, "." & MinVersion.MajorRevision & "." & MinVersion.MinorRevision, "")
                Dim Right As String = MaxVersion.Minor & If(ShowRevision, "." & MaxVersion.MajorRevision & "." & MaxVersion.MinorRevision, "")
                Requirement = "需要 Java " & If(Left = Right, Left, Left & " ~ " & Right)
            End If
            Dim JavaCurrent As String = UserJava.MajorVersion & If(ShowRevision, "." & UserJava.Version.MajorRevision & "." & UserJava.Version.MinorRevision, "")
            If GameInstance IsNot Nothing AndAlso Settings.Get(Of Boolean)("VersionAdvanceJava", GameInstance) Then
                '直接跳過彈窗
                Logger.Warn($"設定中指定了使用 Java {JavaCurrent}，但當前版本{Requirement}，這可能會導致遊戲崩潰！")
                AllowedJavaList = New List(Of JavaEntry) From {UserJava}
            Else
                Select Case MyMsgBox("你在設定中手動指定了使用 Java " & JavaCurrent & "，但當前" & Requirement & "。" & vbCrLf &
                            "如果強制使用該 Java，可能導致遊戲崩潰。" & vbCrLf &
                            "你也可以將 遊戲 Java 設定修改為 自動選擇。" & vbCrLf &
                            vbCrLf &
                            " - 指定的 Java：" & UserJava.ToString,
                            "Java 相容性警告", "讓 PCL 自動選擇", "強制使用該 Java", "取消")
                    Case 1 '讓 PCL 自動選擇
                    Case 2 '強制使用指定的 Java
                        Logger.Info("已強制使用使用者指定的不相容 Java")
                        AllowedJavaList = New List(Of JavaEntry) From {UserJava}
                    Case 3 '取消啟動
                        Throw New Exception(CancelException)
                End Select
            End If

ExitUserJavaCheck:
#End Region

            '若依然未找到適合的 Java，直接返回
            If Not AllowedJavaList.Any() Then Return Nothing

            '優先使用特定目錄下的 Java
            For Each Java In AllowedJavaList
                '如果在官啟資料夾啟動，會將官啟自帶 Java 錯誤視作 MC 資料夾指定 Java，導致了 #2054 的第二例
                If Java.PathFolder.Contains(".minecraft\cache\java") Then Continue For
                If Java.PathFolder.Contains("PCL\MyDownload\") Then Continue For '#5780
                If TargetJavaList.Contains(Java) Then
                    '直接使用指定的 Java
                    AllowedJavaList = New List(Of JavaEntry) From {Java}
                    Logger.Info($"優先使用特定路徑下的 Java：{Java}")
                    GoTo UserPass
                End If
            Next
UserPass:

            '對適合的 Java 進行排序
            AllowedJavaList = AllowedJavaList.SortByComparison(AddressOf JavaSorter)
            Logger.Info($"排序後的 Java 優先順序：")
            For Each Java In AllowedJavaList
                Logger.Info($"- {Java}")
            Next

            '檢查選定的 Java，若測試失敗則嘗試進行搜尋
            Dim SelectedJava = AllowedJavaList.First
            Try
                SelectedJava.Check()
            Catch ex As ThreadInterruptedException
                Throw
            Catch ex As Exception
                If ex.InnerException IsNot Nothing AndAlso TypeOf ex.InnerException Is ThreadInterruptedException Then Throw ex.InnerException
                Logger.Warn(ex, "最終選定的 Java 已無法使用，嘗試進行搜尋")
                AllowedJavaList = New List(Of JavaEntry)
                JavaSearchLoader.Start(IsForceRestart:=True)
                GoTo RetryGet
            End Try

            '返回
            Logger.Info($"最終選定的 Java：{AllowedJavaList.First}")
            Return SelectedJava

        Catch ex As ThreadInterruptedException
            Logger.Warn(ex, "查詢符合條件的 Java 時出現載入器中斷")
            Return Nothing
        Catch ex As Exception
            If ex.Message = "$$" Then Throw ex
            Logger.Error(ex, "查詢符合條件的 Java 失敗")
            Return Nothing
        End Try
    End Function
    ''' <summary>
    ''' 是否強制指定了 64 位 Java。如果沒有強制指定，返回是否安裝了 64 位 Java。
    ''' </summary>
    Public Function JavaIs64Bit(Optional GameInstance As McInstance = Nothing) As Boolean
        Try
            '檢查強制指定
            Dim UserSetup As String = Settings.Get(Of String)("LaunchArgumentJavaSelect")
            If GameInstance IsNot Nothing Then
                Dim UserSetupVersion As String = Settings.Get(Of String)("VersionArgumentJavaSelect", Instance:=GameInstance)
                If UserSetupVersion <> "使用全域性設定" Then UserSetup = UserSetupVersion
            End If
            If UserSetup <> "" Then
                Dim UserJava As JavaEntry = Nothing
                Try
                    UserJava = JavaEntry.FromJson(GetJson(UserSetup))
                Catch ex As Exception
                    Logger.Warn(ex, "版本指定的 Java 資訊已損壞，已重置版本設定中指定的 Java")
                    Settings.Set("VersionArgumentJavaSelect", "使用全域性設定", Instance:=GameInstance)
                    GoTo NoUserJava
                End Try
                For Each Java In JavaList
                    If Java.PathFolder = UserJava.PathFolder Then Return UserJava.Is64Bit
                Next
            End If
NoUserJava:
            '檢查列表
            For Each Java In JavaList
                If Java.Is64Bit Then Return True
            Next
            Return False
        Catch ex As Exception
            Logger.Error(ex, "檢查 Java 類別時出錯")
            Settings.Set("LaunchArgumentJavaSelect", "")
            Return True
        End Try
    End Function
    ''' <summary>
    ''' 將 Java 按照適用性排序。
    ''' </summary>
    Public Function JavaSorter(Left As JavaEntry, Right As JavaEntry) As Boolean
        '1. 儘量在當前資料夾或當前 Minecraft 資料夾
        Dim ProgramPathParent As String, MinecraftPathParent As String = ""
        Dim PathInfo = DirectoryUtils.GetInfo(PathExeFolder)
        ProgramPathParent = PathUtils.RemoveExtendedPrefix(If(PathInfo.Parent, PathInfo).FullName)
        Dim PathMcInfo = DirectoryUtils.GetInfo(McFolderSelected)
        If McFolderSelected <> "" Then MinecraftPathParent = PathUtils.RemoveExtendedPrefix(If(PathMcInfo.Parent, PathMcInfo).FullName)
        If Left.PathFolder.StartsWithF(ProgramPathParent) AndAlso Not Right.PathFolder.StartsWithF(ProgramPathParent) Then Return True
        If Not Left.PathFolder.StartsWithF(ProgramPathParent) AndAlso Right.PathFolder.StartsWithF(ProgramPathParent) Then Return False
        If McFolderSelected <> "" Then
            If Left.PathFolder.StartsWithF(MinecraftPathParent) AndAlso Not Right.PathFolder.StartsWithF(MinecraftPathParent) Then Return True
            If Not Left.PathFolder.StartsWithF(MinecraftPathParent) AndAlso Right.PathFolder.StartsWithF(MinecraftPathParent) Then Return False
        End If
        '2. 儘量使用 64 位
        If Left.Is64Bit AndAlso Not Right.Is64Bit Then Return True
        If Not Left.Is64Bit AndAlso Right.Is64Bit Then Return False
        '3. 儘量不使用 JDK
        If Left.IsJre AndAlso Not Right.IsJre Then Return True
        If Not Left.IsJre AndAlso Right.IsJre Then Return False
        '4. Java 大版本
        If Left.MajorVersion <> Right.MajorVersion Then
            '                             Java  7   8   9  10  11  12 13 14 15  16  17  18  19  20
            Dim Weight = {0, 1, 2, 3, 4, 5, 6, 14, 30, 10, 12, 15, 13, 9, 8, 7, 11, 31, 29, 16, 17} '更高的版本指定為 20，且越低越好
            Return If(Left.MajorVersion > 20, 20 - Left.MajorVersion * 0.0001, Weight.ElementAtOrDefault(Left.MajorVersion)) >=
                   If(Right.MajorVersion > 20, 20 - Right.MajorVersion * 0.0001, Weight.ElementAtOrDefault(Right.MajorVersion))
        End If
        '5. 最次級版本號更接近 51
        Return Math.Abs(Left.Version.Revision - 51) <= Math.Abs(Right.Version.Revision - 51)
    End Function

#Region "搜尋"

    ''' <summary>
    ''' 模糊搜尋並獲取所有可用的 Java，並在結束後更新設定頁面顯示。輸出將直接寫入 JavaList。
    ''' </summary>
    Public JavaSearchLoader As New LoaderTask(Of Integer, Integer)("查詢 Java", AddressOf JavaSearchLoaderSub) With {.ProgressWeight = 2}
    Private Sub JavaSearchLoaderSub(Loader As LoaderTask(Of Integer, Integer))
        If FrmSetupLaunch IsNot Nothing Then
            RunInUiWait(
            Sub()
                FrmSetupLaunch.ComboArgumentJava.Items.Clear()
                FrmSetupLaunch.ComboArgumentJava.Items.Add(New ComboBoxItem With {.Content = "載入中……", .IsSelected = True})
            End Sub)
        End If
        If FrmInstanceSetup IsNot Nothing Then
            RunInUiWait(
            Sub()
                FrmInstanceSetup.ComboArgumentJava.Items.Clear()
                FrmInstanceSetup.ComboArgumentJava.Items.Add(New ComboBoxItem With {.Content = "載入中……", .IsSelected = True})
            End Sub)
        End If

        Try

            '可能包含 Java 的資料夾列表，以 “\” 結尾，且僅包含 “\”
            'Key：資料夾地址
            'Value: 是否為玩家手動匯入
            Dim JavaPreList As New Dictionary(Of String, Boolean)

#Region "模糊查詢可能可用的 Java"

            '查詢環境變數中的 Java
            For Each PathInEnv As String In (PathEnv & ";" & PathJavaHome).Replace("\\", "\").Replace("/", "\").Split(";")
                PathInEnv = PathInEnv.Trim(" """.ToCharArray())
                If PathInEnv = "" Then Continue For
                If Not PathInEnv.EndsWithF("\") Then PathInEnv += "\"
                '粗略檢查有效性
                If FileUtils.Exists(PathInEnv & "javaw.exe") Then JavaPreList(PathInEnv) = False
            Next
            '查詢磁碟中的 Java
            For Each Disk As DriveInfo In DriveInfo.GetDrives()
                If Disk.DriveType = DriveType.Network Then Continue For '跳過網路驅動器（#3705）
                JavaSearchFolder(Disk.Name, JavaPreList, False)
            Next
            '查詢使用者資料夾中的 Java
            JavaSearchFolder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), JavaPreList, False)
            JavaSearchFolder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) & "\.jdks\", JavaPreList, False, IsFullSearch:=True)
            JavaSearchFolder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) & "\.sdkman\candidates\java\", JavaPreList, False, IsFullSearch:=True)
            '查詢啟動器目錄中的 Java
            JavaSearchFolder(PathExeFolder, JavaPreList, False, IsFullSearch:=True)
            '查詢所選 Minecraft 資料夾中的 Java
            If Not String.IsNullOrWhiteSpace(McFolderSelected) AndAlso PathExeFolder <> McFolderSelected Then JavaSearchFolder(McFolderSelected, JavaPreList, False, IsFullSearch:=True)

            '若不全為符號連結，則清除符號連結的地址
            Dim JavaWithoutReparse As New Dictionary(Of String, Boolean)
            For Each Pair In JavaPreList
                Dim Folder As String = Pair.Key.Replace("\\", "\").Replace("/", "\")
                Dim Info As FileSystemInfo = FileUtils.GetInfo(Folder & "javaw.exe")
                Do
                    If Info.Attributes.HasFlag(FileAttributes.ReparsePoint) Then
                        Logger.Info($"位於 {Folder} 的 Java 包含符號連結")
                        Continue For
                    End If
                    Info = If(TypeOf Info Is FileInfo, CType(Info, FileInfo).Directory, CType(Info, DirectoryInfo).Parent)
                Loop While Info IsNot Nothing
                Logger.Info($"位於 {Folder} 的 Java 不含符號連結")
                JavaWithoutReparse.Add(Pair.Key, Pair.Value)
            Next
            If JavaWithoutReparse.Any Then JavaPreList = JavaWithoutReparse

            '若不全為特殊引用，則清除特殊引用的地址
            Dim JavaWithoutInherit As New Dictionary(Of String, Boolean)
            For Each Pair In JavaPreList
                If Pair.Key.Contains("java8path_target_") OrElse Pair.Key.Contains("javapath_target_") OrElse Pair.Key.Contains("javatmp") OrElse Pair.Key.Contains("system32") Then
                    Logger.Info($"位於 {Pair.Key} 的 Java 位於特殊路徑，不應優先使用")
                Else
                    JavaWithoutInherit.Add(Pair.Key, Pair.Value)
                End If
            Next
            If JavaWithoutInherit.Any Then JavaPreList = JavaWithoutInherit

#End Region

#Region "新增玩家手動匯入的 Java"

            Dim ImportedJava As String = Settings.Get(Of String)("LaunchArgumentJavaAll")
            Try
                For Each JavaJsonObject In GetJson(ImportedJava)
                    Dim Entry = JavaEntry.FromJson(JavaJsonObject)
                    If Entry.IsUserImport Then JavaPreList(Entry.PathFolder) = True
                Next
            Catch ex As Exception
                Logger.Error(ex, "Java 列表已損壞")
                Settings.Set("LaunchArgumentJavaAll", "[]")
            End Try

#End Region

            '確保可用並獲取詳細資訊，轉入正式列表
            Dim NewJavaList As New List(Of JavaEntry)
            For Each Entry In JavaPreList.ToList.DistinctBy(Function(a) a.Key.Lower) '#794
                NewJavaList.Add(New JavaEntry(Entry.Key, Entry.Value))
            Next
            NewJavaList = JavaCheckList(NewJavaList).SortByComparison(AddressOf JavaSorter)

            '修改設定項
            Dim AllList As New JArray
            For Each Java In NewJavaList
                AllList.Add(Java.ToJson)
            Next
            Settings.Set("LaunchArgumentJavaAll", AllList.ToString(Newtonsoft.Json.Formatting.None))
            JavaList = NewJavaList

        Catch ex As Exception
            Logger.Error(ex, "搜尋 Java 時出錯")
            JavaList = New List(Of JavaEntry)
        End Try

        Logger.Info($"Java 搜尋完成，發現 {JavaList.Count} 個 Java")
        If FrmSetupLaunch IsNot Nothing Then RunInUi(Sub() FrmSetupLaunch.UpdateJavaComboBox())
        If FrmInstanceSetup IsNot Nothing Then RunInUi(Sub() FrmInstanceSetup.RefreshJavaComboBox())
    End Sub

    ''' <summary>
    ''' 多執行緒檢查列表中的所有 Java 項。
    ''' </summary>
    Private Function JavaCheckList(JavaEntries As List(Of JavaEntry)) As List(Of JavaEntry)
        Logger.Info($"開始確認列表 Java 狀態，共 {JavaEntries.Count} 項")
        Dim Result = New List(Of JavaEntry)
        Dim ListLock As New Object

        '啟動檢查執行緒
        Dim CheckThreads As New List(Of Thread)
        For Each Entry In JavaEntries
            Dim CheckThread As New Thread(
            Sub()
                Try
                    Entry.Check()
                    Logger.Trace($"- {Entry}")
                    SyncLock ListLock
                        Result.Add(Entry)
                    End SyncLock
                Catch ex As ThreadInterruptedException
                Catch ex As Exception
                    If Entry.IsUserImport Then
                        Logger.Error(ex, $"位於 {Entry.PathFolder} 的 Java 存在異常，將被自動移除", LogBehavior.Toast)
                    Else
                        Logger.Warn(ex, $"位於 {Entry.PathFolder} 的 Java 存在異常")
                    End If
                End Try
            End Sub)
            CheckThreads.Add(CheckThread)
            CheckThread.Start()
        Next

        '等待構造執行緒完成
Wait:
        Thread.Sleep(10)
        For Each CheckThread In CheckThreads
            If CheckThread.IsAlive Then GoTo Wait
        Next
        Return Result
    End Function
    ''' <summary>
    ''' 模糊搜尋指定資料夾下的 Java，並只進行粗略的檢查。這不會搜尋全部路徑。
    ''' </summary>
    ''' <param name="OriginalPath">開始搜尋的起始路徑，不限制結尾。</param>
    ''' <param name="IsFullSearch">搜尋當前資料夾下的全部資料夾（此引數不會傳遞到子資料夾）。</param>
    Private Sub JavaSearchFolder(OriginalPath As String, ByRef Results As Dictionary(Of String, Boolean), Source As Boolean, Optional IsFullSearch As Boolean = False)
        Try
            Logger.Info($"開始{If(IsFullSearch, "完全", "部分")}遍歷查詢：{OriginalPath}")
            JavaSearchFolder(DirectoryUtils.GetInfo(OriginalPath), Results, Source, IsFullSearch)
        Catch ex As UnauthorizedAccessException
            Logger.Info($"遍歷查詢 Java 時遭遇無許可權的資料夾：{OriginalPath}")
        Catch ex As Exception
            Logger.Warn(ex, $"遍歷查詢 Java 時出錯（{OriginalPath}）")
        End Try
    End Sub
    ''' <summary>
    ''' 模糊搜尋指定資料夾下的 Java，並只進行粗略的檢查。這不會搜尋全部路徑。
    ''' </summary>
    ''' <param name="OriginalPath">開始搜尋的起始路徑，不限制結尾。</param>
    ''' <param name="IsFullSearch">搜尋當前資料夾下的全部資料夾（此引數不會傳遞到子資料夾）。</param>
    Private Sub JavaSearchFolder(OriginalPath As DirectoryInfo, ByRef Results As Dictionary(Of String, Boolean), Source As Boolean, Optional IsFullSearch As Boolean = False)
        Try
            '確認目錄存在
            If Not OriginalPath.Exists Then Return
            Dim Folder As String = PathUtils.AddSlashSuffix(PathUtils.ForCompare(OriginalPath.FullName))
            '若該目錄有 Java，則加入結果
            If FileUtils.Exists(Folder & "javaw.exe") Then Results(Folder) = Source
            '查詢其下的所有資料夾
            '不應使用網易的 Java：https://github.com/Meloong-Git/PCL/issues/1279#issuecomment-2761489121
            Static Keywords As String() = {
                "java", "jdk", "jre", "env", "環境", "run", "軟體", "mc", "dragon", "well", "bin", "sdk", "candidate", "current",
                "software", "cache", "temp", "corretto", "roaming", "users", "craft", "program", "世界", "net",
                "遊戲", "oracle", "game", "file", "data", "jvm", "服務", "server", "客戶", "client", "整合",
                "應用", "執行", "前置", "mojang", "官啟", "官方", "新建資料夾", "eclipse", "microsoft", "hotspot",
                "runtime", "x86", "x64", "arm", "forge", "原版", "optifine", "官方", "啟動", "hmcl", "mod", "forge", "fabric",
                "download", "launch", "程式", "path", "version", "baka", "pcl", "zulu", "local", "packages", "4297127d64ec6", "1.", "啟動", "jbr"}
            For Each FolderInfo As DirectoryInfo In OriginalPath.EnumerateDirectories
                If FolderInfo.Attributes.HasFlag(FileAttributes.ReparsePoint) Then Continue For '跳過符號連結
                Dim SearchEntry = PathUtils.GetLastPart(FolderInfo.Name).Lower '用於搜尋的字串
                If IsFullSearch OrElse
                   OriginalPath.Name.Lower = "users" OrElse Val(SearchEntry) > 0 OrElse Keywords.Any(Function(w) SearchEntry.Contains(w)) OrElse SearchEntry = "bin" Then
                    JavaSearchFolder(FolderInfo, Results, Source)
                End If
            Next
        Catch ex As UnauthorizedAccessException
            Logger.Trace(Function() $"遍歷查詢 Java 時遭遇無許可權的資料夾（{OriginalPath.FullName}）：{ex.GetDisplay(False)}")
        Catch ex As Exception
            Logger.Warn(ex, $"遍歷查詢 Java 時出錯（{OriginalPath.FullName}）")
        End Try
    End Sub

#End Region

#Region "下載"

    ''' <summary>
    ''' 獲取下載 Java 的載入器。需要開啟 IsForceRestart 以正常重新整理 Java 列表。
    ''' </summary>
    Public Function GetJavaDownloadLoader() As LoaderCombo(Of String)
        Dim JavaDownloadLoader As New LoaderDownload("下載 Java 檔案", New List(Of NetFile)) With {.ProgressWeight = 10}
        Dim Loader = New LoaderCombo(Of String)($"下載 Java", {
            New LoaderTask(Of String, List(Of NetFile))("獲取 Java 下載資訊", AddressOf JavaFileList) With {.ProgressWeight = 2},
            JavaDownloadLoader,
            JavaSearchLoader
        })
        AddHandler JavaDownloadLoader.OnStateChangedThread,
        Sub(Raw As LoaderBase, NewState As LoadState, OldState As LoadState)
            If (NewState = LoadState.Failed OrElse NewState = LoadState.Interrupted) AndAlso LastJavaBaseDir IsNot Nothing Then
                Logger.Warn($"由於下載未完成，清理未下載完成的 Java 檔案：{LastJavaBaseDir}")
                DirectoryUtils.Delete(LastJavaBaseDir)
            ElseIf NewState = LoadState.Finished Then
                LastJavaBaseDir = Nothing
            End If
        End Sub
        JavaDownloadLoader.HasOnStateChangedThread = True
        Return Loader
    End Function
    Private LastJavaBaseDir As String = Nothing '用於在下載中斷或失敗時刪除未完成下載的 Java 資料夾，防止殘留只下了一半但 -version 能跑的 Java
    Private Sub JavaFileList(Loader As LoaderTask(Of String, List(Of NetFile)))
        Logger.Info("開始獲取 Java 下載資訊")
        Dim IndexFileStr As String = NetRequestByLoader(DlVersionListOrder(
            {"https://piston-meta.mojang.com/v1/products/java-runtime/2ec0cc96c44e5a76b9c8b7c39df7210883d12871/all.json"},
            {"https://bmclapi2.bangbang93.com/v1/products/java-runtime/2ec0cc96c44e5a76b9c8b7c39df7210883d12871/all.json"}
        ), IsJson:=True)
        '查詢要下載的目標 Java
        Dim TargetEntry As JProperty = Nothing
        Dim Components As JObject = CType(GetJson(IndexFileStr), JObject)($"windows-x{If(Is32BitSystem, "86", "64")}")
        If Components.ContainsKey(Loader.Input) Then '精確匹配
            TargetEntry = Components.Property(Loader.Input)
        Else '模糊匹配
            TargetEntry = Components.Properties.FirstOrDefault(
                Function(c) c.Value IsNot Nothing AndAlso c.Value.ToArray.FirstOrDefault()?("version")("name").ToString.StartsWithF(Loader.Input))
            If TargetEntry Is Nothing Then Throw New Exception($"未能找到所需的 Java {Loader.Input}")
        End If
        Dim TargetComponent = TargetEntry.Value.ToArray.FirstOrDefault
        If TargetComponent Is Nothing Then Throw New Exception($"Mojang 未提供所需的 Java {Loader.Input}")
        '獲取檔案列表
        Dim Address As String = TargetComponent("manifest")("url")
        McLaunchLog($"準備下載 Java {TargetComponent("version")("name")}（{TargetEntry.Name}）：{Address}")
        Dim ListFileStr As String = NetRequestByLoader(DlSourceOrder({Address}, {Address.Replace("piston-meta.mojang.com", "bmclapi2.bangbang93.com")}), IsJson:=True)
        LastJavaBaseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) & "\.minecraft\runtime\" & TargetEntry.Name & "\"
        Dim Results As New List(Of NetFile)
        For Each File As JProperty In CType(GetJson(ListFileStr), JObject)("files")
            If CType(File.Value, JObject)("downloads")?("raw") Is Nothing Then Continue For
            Dim Info As JObject = CType(File.Value, JObject)("downloads")("raw")
            Dim Checker As New FileChecker(ActualSize:=Info("size"), Hash:=Info("sha1"))
            If Checker.Hash = "12976a6c2b227cbac58969c1455444596c894656" OrElse Checker.Hash = "c80e4bab46e34d02826eab226a4441d0970f2aba" OrElse Checker.Hash = "84d2102ad171863db04e7ee22a259d1f6c5de4a5" Then
                '跳過 3 個無意義大量重複檔案（#3827）
                Continue For
            End If
            If Checker.Check(LastJavaBaseDir & File.Name) Is Nothing Then Continue For '跳過已存在的檔案
            Dim Url As String = Info("url")
            Results.Add(New NetFile(DlSourceOrder({Url}, {Url.Replace("piston-data.mojang.com", "bmclapi2.bangbang93.com")}), LastJavaBaseDir & File.Name, Checker))
        Next
        Loader.Output = Results
        Logger.Info($"需要下載 {Results.Count} 個檔案，目標資料夾：{LastJavaBaseDir}")
    End Sub

#End Region

End Module

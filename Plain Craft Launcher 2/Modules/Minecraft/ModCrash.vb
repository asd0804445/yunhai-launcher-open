Public Class CrashAnalyzer

    '建構函式
    Private TempFolder As String
    Private TargetInstance As McInstance
    Public Sub New(Optional TargetInstance As McInstance = Nothing)
        Me.TargetInstance = TargetInstance
        '構建檔案結構
        TempFolder = RequestTaskTempFolder()
        DirectoryUtils.Create(TempFolder & "Temp\")
        DirectoryUtils.Create(TempFolder & "Report\")
        Logger.Info($"崩潰分析暫存資料夾：{TempFolder}")
    End Sub

    '1：準備用於分析的 Log 檔案
    Private AnalyzeRawFiles As New List(Of KeyValuePair(Of String, String())) '暫存的日誌檔案：檔案完整路徑 -> 檔案內容
    ''' <summary>
    ''' 將可用於分析的日誌儲存到 AnalyzeRawFiles。
    ''' </summary>
    ''' <param name="LatestLog">從 PCL 捕獲到的最後 200 行程式輸出。</param>
    Public Sub Collect(VersionPathIndie As String, Optional LatestLog As IList(Of String) = Nothing)
        Logger.Info("步驟 1：收集日誌檔案")

        '簡單收集可能的日誌檔案路徑
        Dim PossibleLogs As New List(Of String)
        Try
            PossibleLogs.AddRange(DirectoryUtils.GetFiles(VersionPathIndie & "crash-reports\"))
        Catch ex As Exception
            Logger.Warn(ex, "收集 Minecraft 崩潰日誌資料夾下的日誌失敗")
        End Try
        Try
            For Each File In DirectoryUtils.GetInfo(VersionPathIndie).Parent.Parent.EnumerateFiles
                If If(File.Extension, "") <> ".log" Then Continue For
                PossibleLogs.Add(PathUtils.RemoveExtendedPrefix(File.FullName))
            Next
        Catch ex As Exception
            Logger.Warn(ex, "收集 Minecraft 主資料夾下的日誌失敗")
        End Try
        Try
            For Each File In DirectoryUtils.GetInfo(VersionPathIndie).EnumerateFiles
                If If(File.Extension, "") <> ".log" Then Continue For
                PossibleLogs.Add(PathUtils.RemoveExtendedPrefix(File.FullName))
            Next
        Catch ex As Exception
            Logger.Warn(ex, "收集 Minecraft 隔離資料夾下的日誌失敗")
        End Try
        PossibleLogs.Add(VersionPathIndie & "logs\latest.log") 'Minecraft 日誌
        PossibleLogs.Add(VersionPathIndie & "logs\debug.log") 'Minecraft Debug 日誌
        PossibleLogs = PossibleLogs.Distinct.ToList

        '確定最新的日誌檔案
        Dim RightLogs As New List(Of String)
        For Each LogFile In PossibleLogs
            Try
                Dim Info = FileUtils.GetInfo(LogFile)
                If Not Info.Exists Then Continue For
                Dim Time = Math.Abs((Info.LastWriteTime - Date.Now).TotalMinutes)
                If Time < 3 AndAlso Info.Length > 0 Then
                    RightLogs.Add(LogFile)
                    Logger.Info($"可能可用的日誌檔案：{LogFile}（{Math.Round(Time, 1)} 分鐘）")
                End If
            Catch ex As Exception
                Logger.Warn(ex, $"確認崩潰日誌時間失敗（{LogFile}）")
            End Try
        Next
        If Not RightLogs.Any() Then Logger.Info("未發現可能可用的日誌檔案")

        '將可能可用的日誌檔案匯出
        For Each FilePath In RightLogs
            Try
                AnalyzeRawFiles.Add(New KeyValuePair(Of String, String())(FilePath, FileUtils.ReadAsLines(FilePath)))
            Catch ex As Exception
                Logger.Warn(ex, $"讀取可能的崩潰日誌檔案失敗（{FilePath}）")
            End Try
        Next
        If LatestLog IsNot Nothing AndAlso LatestLog.Any Then
            Dim RawOutput As String = LatestLog.Join(vbCrLf)
            Logger.Info($"以下為遊戲輸出的最後一段內容：{vbCrLf}{RawOutput}")
            FileUtils.Write(TempFolder & "RawOutput.log", RawOutput)
            AnalyzeRawFiles.Add(New KeyValuePair(Of String, String())(TempFolder & "RawOutput.log", LatestLog.ToArray))
            LatestLog.Clear()
        End If

        Logger.Info($"步驟 1：收集日誌檔案完成，收集到 {AnalyzeRawFiles.Count} 個檔案")
    End Sub
    ''' <summary>
    ''' 從檔案路徑直接匯入日誌檔案或崩潰報告壓縮包。
    ''' </summary>
    Public Sub Import(FilePath As String)
        Logger.Info("步驟 1：自主匯入日誌檔案")

        '嘗試視作壓縮包解壓
        Try
            Dim Info = FileUtils.GetInfo(FilePath)
            If Info.Exists AndAlso Info.Length > 0 AndAlso Not FilePath.EndsWithF(".jar", True) Then
                FileUtils.ExtractToDirectory(FilePath, TempFolder & "Temp\")
                Logger.Info($"已解壓匯入的日誌檔案：{FilePath}")
                GoTo Extracted
            End If
        Catch
        End Try
        '並非壓縮包
        FileUtils.Copy(FilePath, TempFolder & "Temp\" & PathUtils.GetLastPart(FilePath))
        Logger.Info($"已複製匯入的日誌檔案：{FilePath}")
Extracted:

        '匯入其中的日誌檔案
        For Each TargetFile As FileInfo In DirectoryUtils.GetInfo(TempFolder & "Temp\").EnumerateFiles
            Try
                If Not TargetFile.Exists OrElse TargetFile.Length = 0 Then Continue For
                Dim Ext As String = TargetFile.Extension.Lower
                If Ext = ".log" OrElse Ext = ".txt" Then
                    AnalyzeRawFiles.Add(New KeyValuePair(Of String, String())(
                            PathUtils.RemoveExtendedPrefix(TargetFile.FullName), FileUtils.ReadAsLines(TargetFile.FullName)))
                Else
                    FileUtils.Delete(TargetFile.FullName)
                End If
            Catch ex As Exception
                Logger.Warn(ex, "匯入單個日誌檔案失敗")
            End Try
        Next

        Logger.Info($"步驟 1：自主匯入日誌檔案，收集到 {AnalyzeRawFiles.Count} 個檔案")
    End Sub

    '2：確認實際用於分析的 Log 文本
    Private Enum AnalyzeFileType
        HsErr
        MinecraftLog
        ExtraLogFile
        ExtraReportFile
        CrashReport
    End Enum
    Private DirectFile As KeyValuePair(Of String, String())? = Nothing '在彈窗中選擇直接開啟的檔案
    ''' <summary>
    ''' 從 AnalyzeRawFiles 中提取實際有用的文本片段儲存到 AnalyzeFiles，並整理可用於生成報告的檔案。
    ''' 返回是否有足夠資訊可用於分析。
    ''' </summary>
    Public Function Prepare() As Boolean
        Logger.Info("步驟 2：準備日誌文本")

        '對日誌檔案進行分類
        DirectFile = Nothing
        Dim AllFiles As New List(Of KeyValuePair(Of AnalyzeFileType, KeyValuePair(Of String, String())))
        For Each LogFile In AnalyzeRawFiles
            Dim MatchName As String = PathUtils.GetLastPart(LogFile.Key).Lower
            Dim TargetType As AnalyzeFileType
            If MatchName.StartsWithF("hs_err") Then
                TargetType = AnalyzeFileType.HsErr
                If DirectFile Is Nothing Then DirectFile = LogFile
            ElseIf MatchName.StartsWithF("crash-") Then
                TargetType = AnalyzeFileType.CrashReport
                If DirectFile Is Nothing Then DirectFile = LogFile
            ElseIf MatchName = "latest.log" OrElse MatchName = "latest log.txt" OrElse
                   MatchName = "debug.log" OrElse MatchName = "debug log.txt" OrElse
                   MatchName = "遊戲崩潰前的輸出.txt" OrElse MatchName = "rawoutput.log" Then
                TargetType = AnalyzeFileType.MinecraftLog
                DirectFile = LogFile
            ElseIf MatchName = "启动器日志.txt" OrElse MatchName = "PCL2 启动器日志.txt" OrElse MatchName = "PCL 启动器日志.txt" OrElse MatchName = "log1.txt" Then
                If LogFile.Value.Any(Function(s) s.Contains("以下為遊戲輸出的最後一段內容")) Then
                    TargetType = AnalyzeFileType.MinecraftLog
                    If DirectFile Is Nothing Then DirectFile = LogFile
                Else
                    TargetType = AnalyzeFileType.ExtraLogFile
                End If
            ElseIf MatchName.EndsWithF(".log", True) Then
                TargetType = AnalyzeFileType.ExtraLogFile
            ElseIf MatchName.EndsWithF(".txt", True) Then
                TargetType = AnalyzeFileType.ExtraReportFile
            Else
                Logger.Info($"{MatchName} 分類為 Ignore")
                Continue For
            End If
            If LogFile.Value.Any Then
                AllFiles.Add(New KeyValuePair(Of AnalyzeFileType, KeyValuePair(Of String, String()))(TargetType, LogFile))
                Logger.Info($"{MatchName} 分類為 {TargetType}")
            Else
                Logger.Info($"{MatchName} 由於內容為空跳過")
            End If
        Next

        '若只有額外日誌，則將它們視作 Minecraft 日誌
        If AllFiles.Any() AndAlso AllFiles.All(Function(p) p.Key = AnalyzeFileType.ExtraLogFile) Then
            Logger.Info("由於僅發現了額外日誌，將它們視作 Minecraft 日誌進行分析")
            AllFiles = AllFiles.Select(Function(p) New KeyValuePair(Of AnalyzeFileType, KeyValuePair(Of String, String()))(AnalyzeFileType.MinecraftLog, p.Value)).ToList
        End If

        '將分類後的檔案分別寫入
        For Each SelectType In {AnalyzeFileType.MinecraftLog, AnalyzeFileType.HsErr, AnalyzeFileType.ExtraLogFile, AnalyzeFileType.CrashReport}
            '獲取該種類的所有檔案 {檔案路徑 -> 檔案內容行}
            Dim SelectedFiles As New List(Of KeyValuePair(Of String, String()))
            For Each File In AllFiles
                If SelectType = File.Key Then SelectedFiles.Add(File.Value)
            Next
            If Not SelectedFiles.Any() Then Continue For
            Try
                '根據檔案類別判斷
                Select Case SelectType
                    Case AnalyzeFileType.HsErr, AnalyzeFileType.CrashReport
                        '獲取檔案的修改日期
                        Dim DatedFiles As New SortedList(Of Date, KeyValuePair(Of String, String()))()
                        For Each File In SelectedFiles
                            Try
                                DatedFiles.Add(FileUtils.GetInfo(File.Key).LastWriteTime, File)
                            Catch ex As Exception
                                Logger.Warn(ex, "獲取日誌檔案修改時間失敗")
                                DatedFiles.Add(New Date(1900, 1, 1), File)
                            End Try
                        Next
                        '輸出最新的檔案
                        Dim NewestFile As KeyValuePair(Of String, String()) = DatedFiles.Last.Value
                        OutputFiles.Add(NewestFile.Key)
                        If SelectType = AnalyzeFileType.HsErr Then
                            LogHs = GetHeadTailLines(NewestFile.Value, 200, 100)
                            Logger.Info($"輸出報告：{NewestFile.Key}，作為虛擬機器錯誤資訊")
                            Logger.Info($"匯入分析：{NewestFile.Key}，作為虛擬機器錯誤資訊")
                        Else
                            LogCrash = GetHeadTailLines(NewestFile.Value, 300, 700)
                            Logger.Info($"輸出報告：{NewestFile.Key}，作為 Minecraft 崩潰報告")
                            Logger.Info($"匯入分析：{NewestFile.Key}，作為 Minecraft 崩潰報告")
                        End If
                    Case AnalyzeFileType.MinecraftLog
                        LogMc = ""
                        LogMcDebug = ""
                        '建立檔名詞典
                        Dim FileNameDict As New Dictionary(Of String, KeyValuePair(Of String, String()))
                        For Each SelectedFile In SelectedFiles
                            FileNameDict(PathUtils.GetLastPart(SelectedFile.Key).Lower) = SelectedFile
                            OutputFiles.Add(SelectedFile.Key)
                            Logger.Info($"輸出報告：{SelectedFile.Key}，作為 Minecraft 或啟動器日誌")
                        Next
                        '選擇一份最佳的來自啟動器的遊戲日誌
                        For Each FileName As String In {"rawoutput.log", "启动器日志.txt", "log1.txt", "遊戲崩潰前的輸出.txt", "PCL2 启动器日志.txt", "PCL 启动器日志.txt"}
                            If Not FileNameDict.ContainsKey(FileName) Then Continue For
                            Dim CurrentLog = FileNameDict(FileName)
                            '擷取 “以下為遊戲輸出的最後一段內容” 後的內容
                            Dim HasLauncherMark As Boolean = False
                            For Each Line In CurrentLog.Value
                                If HasLauncherMark Then
                                    LogMc += Line & vbLf
                                ElseIf Line.Contains("以下為遊戲輸出的最後一段內容") Then
                                    HasLauncherMark = True
                                    Logger.Info("找到 PCL 輸出的遊戲即時日誌頭")
                                End If
                            Next
                            '匯入後 500 行
                            If Not HasLauncherMark Then LogMc += GetHeadTailLines(CurrentLog.Value, 0, 500)
                            LogMc = LogMc.TrimEnd(vbCrLf.ToCharArray)
                            Logger.Info($"匯入分析：{CurrentLog.Key}，作為啟動器日誌")
                            Exit For
                        Next
                        '選擇一份最佳的 Minecraft Log
                        For Each FileName As String In {"latest.log", "latest log.txt", "debug.log", "debug log.txt"}
                            If Not FileNameDict.ContainsKey(FileName) Then Continue For
                            Dim CurrentLog = FileNameDict(FileName)
                            LogMc += GetHeadTailLines(CurrentLog.Value, 1500, 500)
                            Logger.Info($"匯入分析：{CurrentLog.Key}，作為 Minecraft 日誌")
                            Exit For
                        Next
                        '查詢 Debug Log
                        For Each FileName As String In {"debug.log", "debug log.txt"}
                            If Not FileNameDict.ContainsKey(FileName) Then Continue For
                            Dim CurrentLog = FileNameDict(FileName)
                            LogMcDebug += GetHeadTailLines(CurrentLog.Value, 1000, 0)
                            Logger.Info($"匯入分析：{CurrentLog.Key}，作為 Minecraft Debug 日誌")
                            Exit For
                        Next
                        '兜底
                        If LogMc = "" Then
                            If LogMcDebug <> "" Then '如果沒有找到 Minecraft 日誌，則使用 Debug 日誌作為兜底
                                LogMc = LogMcDebug
                            ElseIf FileNameDict.Any() Then '如果都沒有找到，則使用第一個檔案
                                Dim CurrentLog = FileNameDict.First.Value
                                LogMc += GetHeadTailLines(CurrentLog.Value, 1500, 500)
                                Logger.Info($"匯入分析：{CurrentLog.Key}，作為兜底日誌")
                            Else
                                LogMc = Nothing
                                Throw New Exception("無法找到匹配的 Minecraft Log")
                            End If
                        End If
                        If LogMcDebug = "" Then LogMcDebug = Nothing
                    Case AnalyzeFileType.ExtraLogFile, AnalyzeFileType.ExtraReportFile
                        '全部丟過去
                        For Each SelectedFile In SelectedFiles
                            OutputFiles.Add(SelectedFile.Key)
                            Logger.Info($"輸出報告：{SelectedFile.Key}，不用作分析")
                        Next
                End Select
            Catch ex As Exception
                Logger.Warn(ex, "分類處理日誌檔案時出錯")
            End Try
        Next

        '結束
        Dim Result = LogMc IsNot Nothing OrElse LogHs IsNot Nothing OrElse LogCrash IsNot Nothing
        If Result Then
            Logger.Info($"{("[Crash] 步驟 2：準備日誌文本完成，找到" & If(LogMc Is Nothing, "", "遊戲日誌、") & If(LogMcDebug Is Nothing, "", "遊戲 Debug 日誌、") & If(LogHs Is Nothing, "", "虛擬機器日誌、") & If(LogCrash Is Nothing, "", "崩潰日誌、")).TrimEnd("、")}用作分析")
        Else
            Logger.Info("步驟 2：準備日誌文本完成，沒有任何可供分析的日誌")
        End If
        Return Result
    End Function
    ''' <summary>
    ''' 輸出字串的前後某些行，並統一行尾為 vbLf (正則 \n)、刪除空行和重複行。
    ''' </summary>
    Private Function GetHeadTailLines(Raw As String(), HeadLines As Integer, TailLines As Integer) As String
        If Raw.Length <= HeadLines + TailLines Then Return Raw.Distinct.Join(vbLf)
        Dim Lines As New List(Of String)
        Dim RealHeadLines As Integer = 0, ViewedLines As Integer
        For ViewedLines = 0 To Raw.Length - 1
            If Lines.Contains(Raw(ViewedLines)) Then Continue For
            RealHeadLines += 1
            Lines.Add(Raw(ViewedLines))
            If RealHeadLines >= HeadLines Then Exit For
        Next
        Dim RealTailLines = 0
        For i = Raw.Length - 1 To ViewedLines Step -1
            If Lines.Contains(Raw(i)) Then Continue For
            RealTailLines += 1
            Lines.Insert(RealHeadLines, Raw(i))
            If RealTailLines >= TailLines Then Exit For
        Next
        Dim Result As New StringBuilder
        For Each Line In Lines
            If Line = "" Then Continue For
            Result.Append(Line)
            Result.Append(vbLf)
        Next
        Return Result.ToString
    End Function

    '3：根據文本分析崩潰原因
    Private LogMc As String = Nothing, LogMcDebug As String = Nothing, LogHs As String = Nothing, LogCrash As String = Nothing
    Private LogAll As String
    '可能導致崩潰的原因與附加資訊
    Private CrashReasons As New Dictionary(Of CrashReason, List(Of String))
    ''' <summary>
    ''' 導致崩潰的原因列舉。
    ''' </summary>
    Private Enum CrashReason
        Java虛擬機器引數有誤
        Mod檔案被解壓
        MixinBootstrap缺失
        記憶體不足
        使用JDK
        顯示卡不支援OpenGL
        使用OpenJ9
        Java版本過高
        Java版本不相容
        Mod名稱包含特殊字元
        顯示卡驅動不支援導致無法設定畫素格式
        極短的程式輸出
        Intel驅動不相容導致EXCEPTION_ACCESS_VIOLATION 'https://bugs.mojang.com/browse/MC-32606
        AMD驅動不相容導致EXCEPTION_ACCESS_VIOLATION 'https://bugs.mojang.com/browse/MC-31618
        Nvidia驅動不相容導致EXCEPTION_ACCESS_VIOLATION
        玩家手動觸發除錯崩潰
        光影或資源包導致OpenGL1282錯誤
        檔案或內容校驗失敗
        確定Mod導致遊戲崩潰
        懷疑Mod導致遊戲崩潰
        Mod配置檔案導致遊戲崩潰
        ModMixin失敗
        Mod載入器報錯
        Mod初始化失敗
        堆疊分析發現關鍵字
        堆疊分析發現Mod名稱
        OptiFine導致無法載入世界 'https://www.minecraftforum.net/forums/support/java-edition-support/3051132-exception-ticking-world
        特定方塊導致崩潰
        特定實體導致崩潰
        材質過大或顯示卡配置不足
        沒有可用的分析檔案
        使用32位Java導致JVM無法分配足夠多的記憶體
        Mod重複安裝
        Mod互不相容
        OptiFine與Forge不相容
        Fabric報錯
        Fabric報錯並給出解決方案
        Forge報錯
        低版本Forge與高版本Java不相容
        版本Json中存在多個Forge
        Mod過多導致超出ID限制
        NightConfig的Bug
        ShadersMod與OptiFine同時安裝
        Forge安裝不完整
        Mod需要Java11
        Mod缺少前置或MC版本錯誤
    End Enum
    ''' <summary>
    ''' 根據 AnalyzeLogs 與可能的版本資訊分析崩潰原因。
    ''' </summary>
    Public Sub Analyze()
        Logger.Info("步驟 3：分析崩潰原因")
        LogAll = If(LogMc, If(LogMcDebug, "")) & If(LogHs, "") & If(LogCrash, "")

        '1. 精準日誌匹配，中/高優先順序
        AnalyzeCrit1()
        If CrashReasons.Any Then GoTo Done
        AnalyzeCrit2()
        If CrashReasons.Any Then GoTo Done

        '2. 堆疊分析
        If LogAll.Contains("orge") OrElse LogAll.Contains("abric") OrElse LogAll.Contains("uilt") OrElse LogAll.Contains("iteloader") Then
            Dim Keywords As New List(Of String)
            '崩潰日誌
            If LogCrash IsNot Nothing Then
                Logger.Info("開始進行崩潰日誌堆疊分析")
                Keywords.AddRange(AnalyzeStackKeyword(LogCrash.BeforeFirst("System Details")))
            End If
            'Minecraft 日誌
            If LogMc IsNot Nothing Then
                Dim Fatals As List(Of String) = LogMc.RegexSearch("/FATAL] .+?(?=[\n]+\[)").ToList
                If LogMc.Contains("Unreported exception thrown!") Then Fatals.Add(LogMc.Between("Unreported exception thrown!", "at oolloo.jlw.Wrapper"))
                Logger.Info($"開始進行 Minecraft 日誌堆疊分析，發現 {Fatals.Count} 個報錯項")
                For Each Fatal In Fatals
                    Keywords.AddRange(AnalyzeStackKeyword(Fatal))
                Next
            End If
            '虛擬機器日誌
            If LogHs IsNot Nothing Then
                Logger.Info("開始進行虛擬機器堆疊分析")
                Dim StackLogs As String = LogHs.Between("T H R E A D", "Registers:")
                Keywords.AddRange(AnalyzeStackKeyword(StackLogs))
            End If
            'Mod 名稱分析
            If Keywords.Any Then
                Dim Names = AnalyzeModName(Keywords)
                If Names Is Nothing Then
                    AppendReason(CrashReason.堆疊分析發現關鍵字, Keywords)
                Else
                    AppendReason(CrashReason.堆疊分析發現Mod名稱, Names)
                End If
                GoTo Done
            End If
        Else
            Logger.Info("可能並未安裝 Mod，不進行堆疊分析")
        End If

        '3. 精準日誌匹配，低優先順序
        AnalyzeCrit3()

        '輸出到日誌
Done:
        If Not CrashReasons.Any() Then
            Logger.Info("步驟 3：分析崩潰原因完成，未找到可能的原因")
        Else
            Logger.Info($"步驟 3：分析崩潰原因完成，找到 {CrashReasons.Count} 條可能的原因")
            For Each Reason In CrashReasons
                Logger.Info($"- {Reason.Key}{If(Reason.Value.Any, "（" & Reason.Value.Join("；"c) & "）", "")}")
            Next
        End If
    End Sub
    ''' <summary>
    ''' 增加一個可能的崩潰原因。
    ''' </summary>
    Private Sub AppendReason(Reason As CrashReason, Optional Additional As IEnumerable(Of String) = Nothing)
        If CrashReasons.ContainsKey(Reason) Then
            If Additional IsNot Nothing Then
                CrashReasons(Reason).AddRange(Additional)
                CrashReasons(Reason) = CrashReasons(Reason).Distinct.ToList
            End If
        Else
            CrashReasons.Add(Reason, New List(Of String)(If(Additional, {}).ToList))
        End If
        Logger.Info($"可能的崩潰原因：{Reason}{If(Additional IsNot Nothing AndAlso Additional.Any, "（" & Additional.Join("；"c) & "）", "")}")
    End Sub
    Private Sub AppendReason(Reason As CrashReason, Additional As String)
        AppendReason(Reason, If(String.IsNullOrEmpty(Additional), Nothing, New List(Of String) From {Additional}))
    End Sub

    '具體的分析程式碼
    ''' <summary>
    ''' 進行精準日誌匹配。匹配優先順序高於堆疊分析的崩潰。
    ''' </summary>
    Private Sub AnalyzeCrit1()

        '空白分析
        If LogMc Is Nothing AndAlso LogHs Is Nothing AndAlso LogCrash Is Nothing Then
            AppendReason(CrashReason.沒有可用的分析檔案)
            Return
        End If

        '崩潰報告分析，高優先順序
        If LogCrash IsNot Nothing Then
            If LogCrash.Contains("Unable to make protected final java.lang.Class java.lang.ClassLoader.defineClass") Then AppendReason(CrashReason.Java版本過高)
            If LogCrash.Contains("Failed loading config file ") Then AppendReason(CrashReason.Mod配置檔案導致遊戲崩潰, {TryAnalyzeModName(If(LogCrash.RegexSeek("(?<=Failed loading config file .+ for modid )[^\n]+"), "").TrimEnd(vbCrLf)).First, If(LogCrash.RegexSeek("(?<=Failed loading config file ).+(?= of type)"), "").TrimEnd(vbCrLf)}) '#7071
        End If

        '遊戲日誌分析
        If LogMc IsNot Nothing Then
            If LogMc.Contains("Unrecognized option:") Then AppendReason(CrashReason.Java虛擬機器引數有誤)
            If LogMc.Contains("Found multiple arguments for option fml.forgeVersion, but you asked for only one") Then AppendReason(CrashReason.版本Json中存在多個Forge)
            If LogMc.Contains("The driver does not appear to support OpenGL") Then AppendReason(CrashReason.顯示卡不支援OpenGL)
            If LogMc.Contains("java.lang.ClassCastException: java.base/jdk") Then AppendReason(CrashReason.使用JDK)
            If LogMc.Contains("java.lang.ClassCastException: class jdk.") Then AppendReason(CrashReason.使用JDK)
            If LogMc.Contains("java.lang.NoSuchMethodError: 'void net.minecraft.client.renderer.texture.SpriteContents.<init>") Then AppendReason(CrashReason.OptiFine與Forge不相容)
            If LogMc.Contains("java.lang.NoSuchMethodError: 'java.lang.String com.mojang.blaze3d.systems.RenderSystem.getBackendDescription") Then AppendReason(CrashReason.OptiFine與Forge不相容)
            If LogMc.Contains("java.lang.NoSuchMethodError: 'void net.minecraft.client.renderer.block.model.BakedQuad.<init>") Then AppendReason(CrashReason.OptiFine與Forge不相容)
            If LogMc.Contains("java.lang.NoSuchMethodError: 'void net.minecraftforge.client.gui.overlay.ForgeGui.renderSelectedItemName") Then AppendReason(CrashReason.OptiFine與Forge不相容)
            If LogMc.Contains("java.lang.NoSuchMethodError: 'void net.minecraft.server.level.DistanceManager") Then AppendReason(CrashReason.OptiFine與Forge不相容)
            If LogMc.Contains("java.lang.NoSuchMethodError: 'net.minecraft.network.chat.FormattedText net.minecraft.client.gui.Font.ellipsize") Then AppendReason(CrashReason.OptiFine與Forge不相容)
            If LogMc.Contains("Open J9 is not supported") OrElse LogMc.Contains("OpenJ9 is incompatible") OrElse LogMc.Contains(".J9VMInternals.") Then AppendReason(CrashReason.使用OpenJ9)
            If LogMc.Contains("java.lang.NoSuchFieldException: ucp") Then AppendReason(CrashReason.Java版本過高)
            If LogMc.Contains("because module java.base does not export") Then AppendReason(CrashReason.Java版本過高)
            If LogMc.Contains("java.lang.ClassNotFoundException: jdk.nashorn.api.scripting.NashornScriptEngineFactory") Then AppendReason(CrashReason.Java版本過高)
            If LogMc.Contains("java.lang.ClassNotFoundException: java.lang.invoke.LambdaMetafactory") Then AppendReason(CrashReason.Java版本過高)
            If LogMc.Contains("The directories below appear to be extracted jar files. Fix this before you continue.") Then AppendReason(CrashReason.Mod檔案被解壓)
            If LogMc.Contains("Extracted mod jars found, loading will NOT continue") Then AppendReason(CrashReason.Mod檔案被解壓)
            If LogMc.Contains("java.lang.ClassNotFoundException: org.spongepowered.asm.launch.MixinTweaker") Then AppendReason(CrashReason.MixinBootstrap缺失)
            If LogMc.Contains("Couldn't set pixel format") Then AppendReason(CrashReason.顯示卡驅動不支援導致無法設定畫素格式)
            If LogMc.Contains("java.lang.OutOfMemoryError") OrElse LogMc.Contains("an out of memory error") Then AppendReason(CrashReason.記憶體不足)
            If LogMc.Contains("java.lang.RuntimeException: Shaders Mod detected. Please remove it, OptiFine has built-in support for shaders.") Then AppendReason(CrashReason.ShadersMod與OptiFine同時安裝)
            If LogMc.Contains("java.lang.NoSuchMethodError: sun.security.util.ManifestEntryVerifier") OrElse LogMc.Contains("java.lang.NoSuchMethodError: 'void sun.security.util.ManifestEntryVerifier") Then AppendReason(CrashReason.低版本Forge與高版本Java不相容)
            If LogMc.Contains("1282: Invalid operation") Then AppendReason(CrashReason.光影或資源包導致OpenGL1282錯誤)
            If LogMc.Contains("signer information does not match signer information of other classes in the same package") Then AppendReason(CrashReason.檔案或內容校驗失敗, If(LogMc.RegexSeek("(?<=class "")[^']+(?=""'s signer information)"), "").TrimEnd(vbCrLf))
            If LogMc.Contains("Maybe try a lower resolution resourcepack?") Then AppendReason(CrashReason.材質過大或顯示卡配置不足)
            If LogMc.Contains("java.lang.NoSuchMethodError: net.minecraft.world.server.ChunkManager$ProxyTicketManager.shouldForceTicks(J)Z") AndAlso LogMc.Contains("OptiFine") Then AppendReason(CrashReason.OptiFine導致無法載入世界)
            If LogMc.Contains("Unsupported class file major version") Then AppendReason(CrashReason.Java版本不相容)
            If LogMc.Contains("com.electronwill.nightconfig.core.io.ParsingException: Not enough data available") AndAlso Not CrashReasons.ContainsKey(CrashReason.Mod配置檔案導致遊戲崩潰) Then AppendReason(CrashReason.NightConfig的Bug)
            If LogMc.Contains("Cannot find launch target fmlclient, unable to launch") Then AppendReason(CrashReason.Forge安裝不完整)
            If LogMc.Contains("Invalid paths argument, contained no existing paths") AndAlso LogMc.Contains("libraries\net\minecraftforge\fmlcore") Then AppendReason(CrashReason.Forge安裝不完整)
            If LogMc.Contains("Invalid module name: '' is not a Java identifier") Then AppendReason(CrashReason.Mod名稱包含特殊字元)
            If LogMc.Contains("has been compiled by a more recent version of the Java Runtime (class file version 55.0), this version of the Java Runtime only recognizes class file versions up to") Then AppendReason(CrashReason.Mod需要Java11)
            If LogMc.Contains("java.lang.RuntimeException: java.lang.NoSuchMethodException: no such method: sun.misc.Unsafe.defineAnonymousClass(Class,byte[],Object[])Class/invokeVirtual") Then AppendReason(CrashReason.Mod需要Java11)
            If LogMc.Contains("java.lang.IllegalArgumentException: The requested compatibility level JAVA_11 could not be set. Level is not supported by the active JRE or ASM version") Then AppendReason(CrashReason.Mod需要Java11)
            If LogMc.Contains("Unsupported major.minor version") Then AppendReason(CrashReason.Java版本不相容)
            If LogMc.Contains("Invalid maximum heap size") Then AppendReason(CrashReason.使用32位Java導致JVM無法分配足夠多的記憶體)
            If LogMc.Contains("Could not reserve enough space") Then
                If LogMc.Contains("for 1048576KB object heap") Then
                    AppendReason(CrashReason.使用32位Java導致JVM無法分配足夠多的記憶體)
                Else
                    AppendReason(CrashReason.記憶體不足)
                End If
            End If
            '確定的 Mod 導致崩潰
            If LogMc.Contains("Caught exception from ") Then AppendReason(CrashReason.確定Mod導致遊戲崩潰, TryAnalyzeModName(LogMc.RegexSeek("(?<=Caught exception from )[^\n]+?")?.TrimEnd((vbCrLf & " ").ToCharArray)))
            'Mod 重複 / 前置問題
            If LogMc.Contains("DuplicateModsFoundException") Then AppendReason(CrashReason.Mod重複安裝, LogMc.RegexSearch("(?<=\n\t[\w]+ : [A-Z]:[^\n]+(/|\\))[^/\\\n]+?.jar", RegularExpressions.RegexOptions.IgnoreCase))
            If LogMc.Contains("Found a duplicate mod") Then AppendReason(CrashReason.Mod重複安裝, If(LogMc.RegexSeek("Found a duplicate mod[^\n]+"), "").RegexSearch("[^\\/]+.jar", RegularExpressions.RegexOptions.IgnoreCase))
            If LogMc.Contains("Found duplicate mods") Then AppendReason(CrashReason.Mod重複安裝, LogMc.RegexSearch("(?<=Mod ID: ')\w+?(?=' from mod files:)").Distinct.ToList)
            If LogMc.Contains("ModResolutionException: Duplicate") Then AppendReason(CrashReason.Mod重複安裝, If(LogMc.RegexSeek("ModResolutionException: Duplicate[^\n]+"), "").RegexSearch("[^\\/]+.jar", RegularExpressions.RegexOptions.IgnoreCase))
            If LogMc.Contains("Incompatible mods found!") Then '#5006, #5115
                AppendReason(CrashReason.Mod互不相容, If(LogMc.RegexSeek("(?<=Incompatible mods found![\s\S]+: )[\s\S]+?(?=\tat )"), "").BeforeFirst("更多資訊：").Replace("Some of your mods are incompatible with the game or each other!", "").Trim((vbCrLf & " ").ToCharArray))
            End If
            If LogMc.Contains("Missing or unsupported mandatory dependencies:") Then
                AppendReason(CrashReason.Mod缺少前置或MC版本錯誤,
                    LogMc.RegexSearch("(?<=Missing or unsupported mandatory dependencies:)([\n\r]+\t(.*))+", RegularExpressions.RegexOptions.IgnoreCase).
                    Select(Function(s) s.Trim((vbCrLf & vbTab & " ").ToCharArray)).Distinct().ToList())
            End If
        End If

        '虛擬機器日誌分析
        If LogHs IsNot Nothing Then
            If LogHs.Contains("The system is out of physical RAM or swap space") Then AppendReason(CrashReason.記憶體不足)
            If LogHs.Contains("Out of Memory Error") Then AppendReason(CrashReason.記憶體不足)
            If LogHs.Contains("EXCEPTION_ACCESS_VIOLATION") Then
                If LogHs.Contains("# C  [ig") Then AppendReason(CrashReason.Intel驅動不相容導致EXCEPTION_ACCESS_VIOLATION)
                If LogHs.Contains("# C  [atio") Then AppendReason(CrashReason.AMD驅動不相容導致EXCEPTION_ACCESS_VIOLATION)
                If LogHs.Contains("# C  [nvoglv") Then AppendReason(CrashReason.Nvidia驅動不相容導致EXCEPTION_ACCESS_VIOLATION)
            End If
        End If

        '崩潰報告分析
        If LogCrash IsNot Nothing Then
            If LogCrash.Contains("maximum id range exceeded") Then AppendReason(CrashReason.Mod過多導致超出ID限制)
            If LogCrash.Contains("java.lang.OutOfMemoryError") Then AppendReason(CrashReason.記憶體不足)
            If LogCrash.Contains("Pixel format not accelerated") Then AppendReason(CrashReason.顯示卡驅動不支援導致無法設定畫素格式)
            If LogCrash.Contains("Manually triggered debug crash") Then AppendReason(CrashReason.玩家手動觸發除錯崩潰)
            If LogCrash.Contains("has mods that were not found") AndAlso LogCrash.RegexCheck("The Mod File [^\n]+optifine\\OptiFine[^\n]+ has mods that were not found") Then AppendReason(CrashReason.OptiFine與Forge不相容)
            'Mod 導致的崩潰
            If LogCrash.Contains("-- MOD ") Then
                Dim LogCrashMod As String = LogCrash.Between("-- MOD ", "Failure message:")
                If LogCrashMod.ContainsIgnoreCase(".jar") Then
                    AppendReason(CrashReason.確定Mod導致遊戲崩潰, If(LogCrashMod.RegexSeek("(?<=Mod File: ).+"), "").TrimEnd((vbCrLf & " ").ToCharArray))
                Else
                    AppendReason(CrashReason.Mod載入器報錯, If(LogCrash.RegexSeek("(?<=Failure message: )[\w\W]+?(?=\tMod)"), "").Replace(vbTab, " ").TrimEnd((vbCrLf & " ").ToCharArray))
                End If
            End If
            If LogCrash.Contains("Multiple entries with same key: ") Then AppendReason(CrashReason.確定Mod導致遊戲崩潰, TryAnalyzeModName(If(LogCrash.RegexSeek("(?<=Multiple entries with same key: )[^=]+"), "").TrimEnd((vbCrLf & " ").ToCharArray)))
            If LogCrash.Contains("LoaderExceptionModCrash: Caught exception from ") Then AppendReason(CrashReason.確定Mod導致遊戲崩潰, TryAnalyzeModName(If(LogCrash.RegexSeek("(?<=LoaderExceptionModCrash: Caught exception from )[^\n]+"), "").TrimEnd((vbCrLf & " ").ToCharArray)))
            If LogCrash.Contains("Failed loading config file ") Then AppendReason(CrashReason.Mod配置檔案導致遊戲崩潰, {TryAnalyzeModName(If(LogCrash.RegexSeek("(?<=Failed loading config file .+ for modid )[^\n]+"), "").TrimEnd(vbCrLf)).First, If(LogCrash.RegexSeek("(?<=Failed loading config file ).+(?= of type)"), "").TrimEnd(vbCrLf)})
        End If

    End Sub
    ''' <summary>
    ''' 進行精準日誌匹配。匹配優先順序高於堆疊分析的崩潰，但低於上面的。
    ''' 如果第一步已經找到了原因則不執行該檢測。
    ''' </summary>
    Private Sub AnalyzeCrit2()

        'Mixin 分析
        Dim MixinAnalyze =
        Function(LogText As String) As Boolean
            Dim IsMixin As Boolean =
                LogText.Contains("Mixin prepare failed ") OrElse LogText.Contains("Mixin apply failed ") OrElse
                LogText.Contains("MixinApplyError") OrElse LogText.Contains("MixinTransformerError") OrElse
                LogText.Contains("mixin.injection.throwables.") OrElse LogText.Contains(".json] FAILED during )")
            If Not IsMixin Then Return False
            'Mod 名稱匹配
            Dim ModName As String = LogText.RegexSeek("(?<=from mod )[^.\/ ]+(?=\] from)")
            If ModName Is Nothing Then ModName = LogText.RegexSeek("(?<=for mod )[^.\/ ]+(?= failed)")
            If ModName IsNot Nothing Then
                AppendReason(CrashReason.ModMixin失敗, TryAnalyzeModName(ModName.TrimEnd((vbCrLf & " ").ToCharArray)))
                Return True
            End If
            'JSON 名稱匹配
            For Each JsonName In LogText.RegexSearch("(?<=^[^\t]+[ \[{(])[^ \[{(]+\.[^ ]+(?=\.json)", RegularExpressions.RegexOptions.Multiline)
                AppendReason(CrashReason.ModMixin失敗,
                             TryAnalyzeModName(JsonName.Replace("mixins", "mixin").Replace(".mixin", "").Replace("mixin.", "")))
                Return True
            Next
            '沒有明確匹配
            AppendReason(CrashReason.ModMixin失敗)
            Return True
        End Function

        '遊戲日誌分析
        If LogMc IsNot Nothing Then
            'Mixin 崩潰
            Dim IsMixin As Boolean = MixinAnalyze(LogMc)
            '常規資訊
            If LogMc.Contains("An exception was thrown, the game will display an error screen and halt.") Then AppendReason(CrashReason.Forge報錯, LogMc.RegexSeek("(?<=the game will display an error screen and halt.[\n\r]+[^\n]+?Exception: )[\s\S]+?(?=\n\tat)")?.Trim(vbCrLf))
            If LogMc.Contains("A potential solution has been determined:") Then AppendReason(CrashReason.Fabric報錯並給出解決方案, If(LogMc.RegexSeek("(?<=A potential solution has been determined:\n)(\s+ - [^\n]+\n)+"), "").RegexSearch("(?<=\s+)[^\n]+").Join(vbLf))
            If LogMc.Contains("A potential solution has been determined, this may resolve your problem:") Then AppendReason(CrashReason.Fabric報錯並給出解決方案, If(LogMc.RegexSeek("(?<=A potential solution has been determined, this may resolve your problem:\n)(\s+ - [^\n]+\n)+"), "").RegexSearch("(?<=\s+)[^\n]+").Join(vbLf))
            If LogMc.Contains("确定了一种可能的解决方法，这样做可能会解决你的问题：") Then AppendReason(CrashReason.Fabric報錯並給出解決方案, If(LogMc.RegexSeek("(?<=確定了一種可能的解決方法，這樣做可能會解決你的問題：\n)(\s+ - [^\n]+\n)+"), "").RegexSearch("(?<=\s+)[^\n]+").Join(vbLf))
            If Not IsMixin AndAlso LogMc.Contains("due to errors, provided by ") Then '在 #3104 的情況下，這一句導致 OptiFabric 的 Mixin 失敗錯判為 Fabric Loader 載入失敗
                AppendReason(CrashReason.確定Mod導致遊戲崩潰, TryAnalyzeModName(If(LogMc.RegexSeek("(?<=due to errors, provided by ')[^']+"), "").TrimEnd((vbCrLf & " ").ToCharArray)))
            End If
        End If

        '崩潰報告分析
        If LogCrash IsNot Nothing Then
            'Mixin 崩潰
            MixinAnalyze(LogCrash)
            '常規資訊
            If LogCrash.Contains("Suspected Mod") Then
                Dim SuspectsRaw As String = LogCrash.Between("Suspected Mod", "Stacktrace")
                If Not SuspectsRaw.StartsWithF("s: None") Then 'Suspected Mods: None
                    Dim Suspects = SuspectsRaw.RegexSearch("(?<=\n\t[^(\t]+\()[^)\n]+")
                    If Suspects.Any Then AppendReason(CrashReason.懷疑Mod導致遊戲崩潰, TryAnalyzeModName(Suspects))
                End If
            End If
        End If

    End Sub
    ''' <summary>
    ''' 進行精準日誌匹配。匹配優先順序低於堆疊分析的崩潰。
    ''' </summary>
    Private Sub AnalyzeCrit3()

        '遊戲日誌分析
        If LogMc IsNot Nothing Then
            '極短的程式輸出
            If Not (LogMc.Contains("at net.") OrElse LogMc.Contains("INFO]")) AndAlso LogHs Is Nothing AndAlso LogCrash Is Nothing AndAlso LogMc.Length < 100 Then
                AppendReason(CrashReason.極短的程式輸出, LogMc)
            End If
            'Mod 解析錯誤（常見於 Fabric 前置校驗失敗）
            If LogMc.Contains("Mod resolution failed") Then AppendReason(CrashReason.Mod載入器報錯)
            'Mixin 失敗可以導致大量 Mod 例項建立失敗，因此需要放到低優先順序中
            If LogMc.Contains("Failed to create mod instance.") Then AppendReason(CrashReason.Mod初始化失敗, TryAnalyzeModName(If(LogMc.RegexSeek("(?<=Failed to create mod instance. ModID: )[^,]+"), If(LogMc.RegexSeek("(?<=Failed to create mod instance. ModId )[^\n]+(?= for )"), "")).TrimEnd(vbCrLf)))
            '注意：Fabric 的 Warnings were found! 不一定是崩潰原因，它可能是單純的警報
        End If

        '崩潰報告分析
        If LogCrash IsNot Nothing Then
            If LogCrash.Contains(vbTab & "Block location: World: ") Then AppendReason(CrashReason.特定方塊導致崩潰, If(LogCrash.RegexSeek("(?<=\tBlock: Block\{)[^\}]+"), "") & " " & If(LogCrash.RegexSeek("(?<=\tBlock location: World: )\([^\)]+\)"), ""))
            If LogCrash.Contains(vbTab & "Entity's Exact location: ") Then AppendReason(CrashReason.特定實體導致崩潰, If(LogCrash.RegexSeek("(?<=\tEntity Type: )[^\n]+(?= \()"), "") & " (" & If(LogCrash.RegexSeek("(?<=\tEntity's Exact location: )[^\n]+"), "").TrimEnd(vbCrLf.ToCharArray) & ")")
        End If

    End Sub
    ''' <summary>
    ''' 從堆疊中提取 Mod ID 關鍵字。若失敗則返回空列表。
    ''' </summary>
    Private Function AnalyzeStackKeyword(ErrorStack As String) As List(Of String)
        ErrorStack = vbLf & If(ErrorStack, "") & vbLf

        '進行正則匹配
        Dim StackSearchResults As New List(Of String)
        StackSearchResults.AddRange(ErrorStack.RegexSearch("(?<=\n[^{]+)[a-zA-Z_]+\w+\.[a-zA-Z_]+[\w\.]+(?=\.[\w\.$]+\.)"))
        StackSearchResults.AddRange(ErrorStack.RegexSearch("(?<=at [^(]+?\.\w+\$\w+\$)[\w\$]+?(?=\$\w+\()").Select(Function(s) s.Replace("$", "."))) 'Mixin 堆疊：xxx.xxx.xxxx$xxxx$xxx
        StackSearchResults = StackSearchResults.Distinct.ToList

        '檢查堆疊開頭
        Dim PossibleStacks As New List(Of String)
        For Each Stack As String In StackSearchResults
            'If Not Stack.Contains(".") Then Continue For
            For Each IgnoreStack In {
                "java", "sun", "javax", "jdk", "oolloo",
                "org.lwjgl", "com.sun", "net.minecraftforge", "paulscode.sound", "com.mojang", "net.minecraft", "cpw.mods", "com.google", "org.apache", "org.spongepowered", "net.fabricmc", "com.mumfrey",
                "com.electronwill.nightconfig", "it.unimi.dsi",
                "MojangTricksIntelDriversForPerformance_javaw"}
                If Stack.StartsWithF(IgnoreStack) Then GoTo NextStack
            Next
            PossibleStacks.Add(Stack.Trim)
NextStack:
        Next
        PossibleStacks = PossibleStacks.Distinct.ToList
        Logger.Info($"找到 {PossibleStacks.Count} 條可能的堆疊資訊")
        If Not PossibleStacks.Any() Then Return New List(Of String)
        For Each Stack As String In PossibleStacks
            Logger.Info($"- {Stack}")
        Next

        '檢查堆疊關鍵詞
        Dim PossibleWords As New List(Of String)
        For Each Stack As String In PossibleStacks
            Dim Splited = Stack.Split(".")
            For i = 0 To Math.Min(3, Splited.Count - 1) '最多取前 4 節
                Dim Word As String = Splited(i)
                If Word.Length <= 2 OrElse Word.StartsWithF("func_") Then Continue For
                If {"com", "org", "net", "asm", "fml", "mod", "jar", "sun", "lib", "map", "gui", "dev", "nio", "api", "dsi", "top", "mcp",
                    "core", "init", "mods", "main", "file", "game", "load", "read", "done", "util", "tile", "item", "base", "fake", "oshi", "impl", "data", "pool", "task",
                    "forge", "setup", "block", "model", "mixin", "event", "unimi", "netty", "world", "lwjgl", "fakes",
                    "fabric", "gitlab", "common", "server", "config", "mixins", "compat", "loader", "launch", "script", "entity", "assist", "client", "plugin", "modapi", "mojang", "shader", "events", "github", "recipe", "render", "packet", "events",
                    "preinit", "preload", "machine", "reflect", "channel", "general", "handler", "content", "systems", "modules", "service", "scripts", "network",
                    "fastutil", "optifine", "internal", "platform", "override", "fabricmc", "neoforge", "external",
                    "injection", "listeners", "scheduler", "minecraft", "universal", "multipart", "neoforged", "microsoft",
                    "transformer", "transformers", "minecraftforge", "blockentity", "spongepowered", "electronwill", "concurrent"
                   }.Contains(Word.Lower) Then Continue For
                PossibleWords.Add(Word.Trim)
            Next
        Next
        PossibleWords = PossibleWords.Distinct.ToList
        Logger.Info($"從堆疊資訊中找到 {PossibleWords.Count} 個可能的 Mod ID 關鍵詞")
        If PossibleWords.Any Then Logger.Info($"- {PossibleWords.Join(", ")}")
        If PossibleWords.Count > 10 Then
            Logger.Info("關鍵詞過多，考慮匹配出錯，不納入考慮")
            Return New List(Of String)
        Else
            Return PossibleWords
        End If

    End Function
    ''' <summary>
    ''' 根據 Mod 關鍵詞嘗試獲取實際的 Mod 名稱。
    ''' 若失敗則返回 Nothing。
    ''' </summary>
    Private Function AnalyzeModName(Keywords As IEnumerable(Of String)) As List(Of String)
        Dim ModFileNames As New List(Of String)

        '預處理關鍵詞（分割括號）
        Dim RealKeywords As New List(Of String)
        For Each Keyword In Keywords
            For Each SubKeyword In Keyword.Split("(")
                RealKeywords.Add(SubKeyword.Trim(" )".ToCharArray))
            Next
        Next
        Keywords = RealKeywords

        '從崩潰報告獲取 Mod 資訊
        If LogCrash IsNot Nothing AndAlso LogCrash.Contains("A detailed walkthrough of the error") Then
            Dim Details As String = LogCrash.Replace("A detailed walkthrough of the error", "¨")
            Dim IsFabricDetail As Boolean = Details.Contains("Fabric Mods") '是否為 Fabric 資訊格式
            If IsFabricDetail Then
                Details = Details.Replace("Fabric Mods", "¨")
                Logger.Info("崩潰報告中檢測到 Fabric Mod 資訊格式")
            End If
            Details = Details.AfterLast("¨")

            '[Forge] 獲取所有包含 .jar 的行
            '[Fabric] 獲取所有包含 Mod 資訊的行
            Dim ModNameLines As New List(Of String)
            For Each Line In Details.Split(vbLf)
                If (Line.ContainsIgnoreCase(".jar") AndAlso Line.Length - Line.Replace(".jar", "").Length = 4) OrElse '只有一個 .jar
                   (IsFabricDetail AndAlso Line.StartsWithF(vbTab & vbTab) AndAlso Not Line.RegexCheck("\t\tfabric[\w-]*: Fabric")) Then ModNameLines.Add(Line)
            Next
            Logger.Info($"崩潰報告中找到 {ModNameLines.Count} 個可能的 Mod 專案行")

            '獲取 Mod ID 與關鍵詞的匹配行
            Dim HintLines As New List(Of String)
            For Each KeyWord As String In Keywords
                For Each ModString As String In ModNameLines
                    Dim RealModString As String = ModString.Lower.Replace("_", "")
                    If Not RealModString.Contains(KeyWord.Lower.Replace("_", "")) Then Continue For
                    If RealModString.Contains("minecraft.jar") OrElse RealModString.Contains(" forge-") OrElse RealModString.Contains(" mixin-") Then Continue For
                    HintLines.Add(ModString.Trim(vbCrLf.ToCharArray))
                    Exit For
                Next
            Next
            HintLines = HintLines.Distinct.ToList
            Logger.Info($"崩潰報告中找到 {HintLines.Count} 個可能的崩潰 Mod 匹配行")
            For Each ModLine As String In HintLines
                Logger.Info($"- {ModLine}")
            Next

            '從 Mod 匹配行中提取 .jar 檔案的名稱
            For Each Line As String In HintLines
                Dim Name As String
                If IsFabricDetail Then
                    Name = Line.RegexSeek("(?<=: )[^\n]+(?= [^\n]+)")
                Else
                    Name = Line.RegexSeek("(?<=\()[^\t]+.jar(?=\))|(?<=(\t\t)|(\| ))[^\t\|]+.jar", RegularExpressions.RegexOptions.IgnoreCase)
                End If
                If Name IsNot Nothing Then ModFileNames.Add(Name)
            Next

        End If

        '從 debug.log 獲取 Mod 資訊
        If LogMcDebug IsNot Nothing Then

            'Forge: Found valid mod file YungsBetterStrongholds-1.20-Forge-4.0.1.jar with {betterstrongholds} mods - versions {1.20-Forge-4.0.1}
            Dim ModNameLines = LogMcDebug.RegexSearch("(?<=valid mod file ).*", RegularExpressions.RegexOptions.Multiline)
            Logger.Info($"Debug 資訊中找到 {ModNameLines.Count} 個可能的 Mod 專案行")

            '獲取 Mod ID 與關鍵詞的匹配行
            Dim HintLines As New List(Of String)
            For Each KeyWord As String In Keywords
                For Each ModString As String In ModNameLines
                    If ModString.Contains($"{{{KeyWord}}}") Then HintLines.Add(ModString)
                Next
            Next
            HintLines = HintLines.Distinct.ToList
            Logger.Info($"Debug 資訊中找到 {HintLines.Count} 個可能的崩潰 Mod 匹配行")
            For Each ModLine As String In HintLines
                Logger.Info($"- {ModLine}")
            Next

            '從 Mod 匹配行中提取 .jar 檔案的名稱
            For Each Line As String In HintLines
                Dim Name As String
                Name = Line.RegexSeek(".*(?= with)")
                If Name IsNot Nothing Then ModFileNames.Add(Name)
            Next

        End If

        '輸出
        ModFileNames = ModFileNames.Distinct.ToList
        If Not ModFileNames.Any() Then
            Return Nothing
        Else
            Logger.Info($"找到 {ModFileNames.Count} 個可能的崩潰 Mod 檔名")
            For Each ModFileName As String In ModFileNames
                Logger.Info($"- {ModFileName}")
            Next
            Return ModFileNames
        End If
    End Function
    ''' <summary>
    ''' 嘗試從關鍵字獲取 Mod 名稱，若失敗則返回原關鍵字。
    ''' </summary>
    Private Function TryAnalyzeModName(Keyword As String) As List(Of String)
        Dim RawList As New List(Of String) From {If(Keyword, "")}
        If String.IsNullOrEmpty(Keyword) Then Return RawList
        Return If(AnalyzeModName(RawList), RawList)
    End Function
    ''' <summary>
    ''' 嘗試從關鍵字獲取 Mod 名稱，若失敗則返回原關鍵字。
    ''' </summary>
    Private Function TryAnalyzeModName(Keywords As IEnumerable(Of String)) As List(Of String)
        If Not Keywords.Any Then Return Keywords.ToList
        Return If(AnalyzeModName(Keywords), Keywords.ToList)
    End Function

    '4：根據原因輸出資訊
    Private OutputFiles As New List(Of String)
    ''' <summary>
    ''' 彈出崩潰彈窗，並指導匯出崩潰報告。
    ''' </summary>
    Public Sub Output(IsManualAnalyze As Boolean, Optional ExtraFiles As List(Of String) = Nothing)
        '彈窗提示
        FrmMain.ShowWindowToTop()
        Dim Detail As String = GetAnalyzeResult(IsManualAnalyze)
        Select Case MyMsgBox(Detail, If(IsManualAnalyze, "錯誤報告分析結果", "Minecraft 出現錯誤"),
            "確定", If(IsManualAnalyze OrElse DirectFile Is Nothing, "", "檢視輸出"), If(IsManualAnalyze, "", "匯出錯誤報告"),
            Button2Action:=If(IsManualAnalyze OrElse DirectFile Is Nothing, Nothing,
            Sub()
                '彈窗選擇：檢視輸出
                If FileUtils.Exists(DirectFile.Value.Key) Then
                    StartProcess(DirectFile.Value.Key)
                Else
                    Dim FilePath As String = PathTemp & "Crash.txt"
                    FileUtils.Write(FilePath, DirectFile.Value.Value.Join(vbCrLf))
                    StartProcess(FilePath)
                End If
            End Sub))
            Case 3
                '彈窗選擇：匯出錯誤報告
                Dim FileAddress As String = Nothing
                Try
                    '獲取檔案路徑
                    RunInUiWait(Sub() FileAddress = Dialogs.SaveFile("選擇儲存位置", "錯誤報告-" & Date.Now.ToString("G").Replace("/", "-").Replace(":", ".").Replace(" ", "_") & ".zip", filter:={("zip", "Minecraft 錯誤報告")}))
                    If FileAddress Is Nothing Then Return
                    FileUtils.Delete(FileAddress)
                    '輸出診斷資訊
                    FeedbackInfo()
                    Logger.Instance.Flush()
                    '複製檔案
                    If ExtraFiles IsNot Nothing Then OutputFiles.AddRange(ExtraFiles)
                    For Each OutputFile In OutputFiles
                        Dim FileName As String = PathUtils.GetLastPart(OutputFile)
                        Dim FileEncoding As Encoding = Nothing
                        Select Case FileName
                            Case "LatestLaunch.bat"
                                FileName = "启动脚本.bat"
                            Case "Log1.txt"
                                FileName = "PCL 启动器日志.txt"
                                FileEncoding = Encoding.UTF8
                            Case "RawOutput.log"
                                FileName = "遊戲崩潰前的輸出.txt"
                                FileEncoding = Encoding.UTF8
                        End Select
                        If Not FileUtils.Exists(OutputFile) Then Continue For
                        Dim FileContent As String = FileUtils.ReadAsString(OutputFile, FileEncoding)
                        FileContent = FilterUserName(FilterAccessToken(FileContent, If(FileName = "启动脚本.bat", "F", "*")), "*")
                        FileUtils.Write(TempFolder & "Report\" & FileName, FileContent, FileEncoding)
                        Logger.Info($"匯出錯誤報告檔案：{FileName}")
                    Next
                    '匯出報告
                    FileUtils.CreateZipFromDirectory(FileAddress, TempFolder & "Report\")
                    DirectoryUtils.Delete(TempFolder & "Report\")
                    Hint("錯誤報告已匯出！", HintType.Green)
                    OpenExplorer(FileAddress)
                Catch ex As Exception
                    Logger.Error(ex, "匯出錯誤報告失敗")
                    Return
                End Try
        End Select
        '上報
        If IsManualAnalyze Then Return
        Telemetry("Minecraft 崩潰",
                  "Version", If(TargetInstance Is Nothing, "null", TargetInstance.VersionDisplayName),
                  "Detail", FilterUserName(Detail, "*"))
    End Sub
    ''' <summary>
    ''' 獲取崩潰分析的結果描述。
    ''' </summary>
    Private Function GetAnalyzeResult(IsHandAnalyze As Boolean) As String

        '沒有結果的處理
        If Not CrashReasons.Any() Then
            If IsHandAnalyze Then
                Return "很抱歉，PCL 無法確定錯誤原因。"
            Else
                Return $"很抱歉，你的遊戲出現了一些問題……{vbCrLf}如果要尋求幫助，請把錯誤報告檔案發給對方，而不是傳送這個視窗的照片或者截圖。"
            End If
        End If

        '根據不同原因判斷
        Dim Results As New List(Of String)
        For Each Reason In CrashReasons
            Dim Additional As List(Of String) = Reason.Value
            Select Case Reason.Key
                Case CrashReason.Java虛擬機器引數有誤
                    Results.Add("由於 Java 引數有誤，導致遊戲無法繼續執行。\n請檢查進階選項中的 Java 虛擬機器引數和遊戲引數設定是否有誤。")
                Case CrashReason.Mod檔案被解壓
                    Results.Add("由於 Mod 檔案被解壓了，導致遊戲無法繼續執行。\n直接把整個 Mod 檔案放進 Mod 資料夾中即可，若解壓就會導致遊戲出錯。\n\n請刪除 Mod 資料夾中已被解壓的 Mod，然後再啟動遊戲。")
                Case CrashReason.記憶體不足
                    Results.Add("Minecraft 記憶體不足，導致其無法繼續執行。\n這很可能是因為電腦記憶體不足、遊戲分配的記憶體不足，或是配置要求過高。\n\n你可以嘗試在 更多 → 百寶箱 中選擇 記憶體最佳化，然後再啟動遊戲。\n如果還是不行，請在啟動設定中增加為遊戲分配的記憶體，並刪除配置要求較高的材質、Mod、光影。\n如果依然不奏效，請在開始遊戲前儘量關閉其他軟體，或者……換臺電腦？\h")
                Case CrashReason.使用OpenJ9
                    Results.Add("遊戲因為使用 OpenJ9 而崩潰了。\n請在啟動設定的 Java 選擇一項中改用非 OpenJ9 的 Java，然後再啟動遊戲。")
                Case CrashReason.使用JDK
                    Results.Add("遊戲似乎因為使用 JDK，或 Java 版本過高而崩潰了。\n請在啟動設定的 Java 選擇一項中改用 JRE 8（Java 8），然後再啟動遊戲。\n如果你沒有安裝 JRE 8，你可以從網路中下載、安裝一個。")
                Case CrashReason.Java版本過高
                    Results.Add("遊戲似乎因為你所使用的 Java 版本過高而崩潰了。\n請在啟動設定的 Java 選擇一項中改用較低版本的 Java，然後再啟動遊戲。\n如果沒有，可以從網路中下載、安裝一個。")
                Case CrashReason.Java版本不相容
                    Results.Add("遊戲不相容你當前使用的 Java。\n如果沒有合適的 Java，可以從網路中下載、安裝一個。")
                Case CrashReason.Mod名稱包含特殊字元
                    Results.Add("由於有 Mod 的名稱包含特殊字元，導致遊戲崩潰。\n請嘗試修改 Mod 檔名，讓它只包含英文字母、數字、減號（-）、下劃線（_）和小數點，然後再啟動遊戲。")
                Case CrashReason.MixinBootstrap缺失
                    Results.Add("由於缺失 MixinBootstrap，導致遊戲崩潰。\n請嘗試安裝 MixinBootstrap。若安裝後依然崩潰，可以嘗試在檔名前新增英文感嘆號。")
                Case CrashReason.使用32位Java導致JVM無法分配足夠多的記憶體
                    If Environment.Is64BitOperatingSystem Then
                        Results.Add("你似乎正在使用 32 位 Java，這會導致 Minecraft 無法使用所需的記憶體，進而造成崩潰。\n\n請在啟動設定的 Java 選擇一項中改用 64 位的 Java 再啟動遊戲，然後再啟動遊戲。\n如果你沒有安裝 64 位的 Java，你可以從網路中下載、安裝一個。")
                    Else
                        Results.Add("你正在使用 32 位的作業系統，這會導致 Minecraft 無法使用所需的記憶體，進而造成崩潰。\n\n你或許只能重灌 64 位的作業系統來解決此問題。\n如果你的電腦記憶體在 2GB 以內，那或許只能換臺電腦了……\h")
                    End If
                Case CrashReason.Mod缺少前置或MC版本錯誤
                    If Additional.Any Then
                        Results.Add("由於未安裝正確的前置 Mod，導致遊戲退出。\n缺失的依賴項：\n - " & Additional.Join("\n - ") & "\n\n請根據上述資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。")
                    Else
                        Results.Add("由於未安裝正確的前置 Mod，導致遊戲退出。\n請根據錯誤報告中的日誌資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。\h")
                    End If
                Case CrashReason.堆疊分析發現關鍵字
                    If Additional.IsSingle Then
                        Results.Add("你的遊戲遇到了一些問題，PCL 為此找到了一個可疑的關鍵詞：" & Additional.First & "。\n\n如果你知道某個關鍵詞對應的 Mod，那麼有可能就是它引起的錯誤，你也可以檢視錯誤報告獲取詳情。\h")
                    Else
                        Results.Add("你的遊戲遇到了一些問題，PCL 為此找到了以下可疑的關鍵詞：\n - " & Additional.Join(", ") & "\n\n如果你知道某個關鍵詞對應的 Mod，那麼有可能就是它引起的錯誤，你也可以檢視錯誤報告獲取詳情。\h")
                    End If
                Case CrashReason.堆疊分析發現Mod名稱, CrashReason.懷疑Mod導致遊戲崩潰
                    If Additional.IsSingle Then
                        Results.Add("PCL 懷疑名為 " & Additional.First & " 的 Mod 導致了遊戲出錯，但不能完全確定。\n你可以嘗試停用此 Mod，然後觀察遊戲是否還會崩潰。\n\e\h")
                    Else
                        Results.Add("PCL 懷疑以下 Mod 導致了遊戲出錯，但不能完全確定：\n - " & Additional.Join("\n - ") & "\n\n你可以嘗試依次停用上述 Mod，然後觀察遊戲是否還會崩潰。\n\e\h")
                    End If
                Case CrashReason.確定Mod導致遊戲崩潰
                    If Additional.IsSingle Then
                        Results.Add("名為 " & Additional.First & " 的 Mod 導致了遊戲出錯。\n你可以嘗試停用此 Mod，然後觀察遊戲是否還會崩潰。\n\e\h")
                    Else
                        Results.Add("以下 Mod 導致了遊戲出錯：\n - " & Additional.Join("\n - ") & "\n\n你可以嘗試依次停用上述 Mod，然後觀察遊戲是否還會崩潰。\n\e\h")
                    End If
                Case CrashReason.ModMixin失敗
                    If Additional.Count = 0 Then
                        Results.Add("部分 Mod 注入失敗，導致遊戲出錯。\n這一般代表著部分 Mod 與其他 Mod 或當前環境不相容，或是它存在 Bug。\n你可以嘗試逐步停用 Mod，然後觀察遊戲是否還會崩潰，以此定位導致崩潰的 Mod。\n\e\h")
                    ElseIf Additional.IsSingle Then
                        Results.Add("名為 " & Additional.First & " 的 Mod 注入失敗，導致遊戲出錯。\n這一般代表著它與其他 Mod 或當前環境不相容，或是它存在 Bug。\n你可以嘗試停用此 Mod，然後觀察遊戲是否還會崩潰。\n\e\h")
                    Else
                        Results.Add("以下 Mod 導致了遊戲出錯：\n - " & Additional.Join("\n - ") & "\n這一般代表著它們與其他 Mod 或當前環境不相容，或是它存在 Bug。\n你可以嘗試依次停用上述 Mod，然後觀察遊戲是否還會崩潰。\n\e\h")
                    End If
                Case CrashReason.Mod配置檔案導致遊戲崩潰
                    If Additional(1) Is Nothing Then
                        Results.Add("名為 " & Additional.First & " 的 Mod 導致了遊戲出錯。\n\e\h")
                    Else
                        Results.Add("名為 " & Additional.First & " 的 Mod 導致了遊戲出錯：\n其配置檔案 " & Additional(1) & " 存在異常，無法讀取。")
                    End If
                Case CrashReason.Mod初始化失敗
                    If Additional.IsSingle Then
                        Results.Add("名為 " & Additional.First & " 的 Mod 初始化失敗，導致遊戲無法繼續載入。\n你可以嘗試停用此 Mod，然後觀察遊戲是否還會崩潰。\n\e\h")
                    Else
                        Results.Add("以下 Mod 初始化失敗，導致遊戲出錯：\n - " & Additional.Join("\n - ") & "\n\n你可以嘗試依次停用上述 Mod，然後觀察遊戲是否還會崩潰。\n\e\h")
                    End If
                Case CrashReason.特定方塊導致崩潰
                    If Additional.IsSingle Then
                        Results.Add("遊戲似乎因為方塊 " & Additional.First & " 出現了問題。\n\n你可以建立一個新世界，並觀察遊戲的執行情況：\n - 若正常執行，則是該方塊導致出錯，你或許需要使用一些方式刪除此方塊。\n - 若仍然出錯，問題就可能來自其他原因……\h")
                    Else
                        Results.Add("遊戲似乎因為世界中的某些方塊出現了問題。\n\n你可以建立一個新世界，並觀察遊戲的執行情況：\n - 若正常執行，則是某些方塊導致出錯，你或許需要刪除該世界。\n - 若仍然出錯，問題就可能來自其他原因……\h")
                    End If
                Case CrashReason.Mod重複安裝
                    If Additional.Count >= 2 Then
                        Results.Add("你重複安裝了多個相同的 Mod：\n - " & Additional.Join("\n - ") & "\n\n每個 Mod 只能出現一次，請刪除重複的 Mod，然後再啟動遊戲。")
                    Else
                        Results.Add("你可能重複安裝了多個相同的 Mod，導致遊戲出錯。\n\n每個 Mod 只能出現一次，請刪除重複的 Mod，然後再啟動遊戲。\e\h")
                    End If
                Case CrashReason.特定實體導致崩潰
                    If Additional.IsSingle Then
                        If Additional.First.Contains("minecraft:player") Then
                            If Additional.First.Contains(" ") Then
                                Results.Add($"遊戲因為位於 {Additional.First.AfterFirst(" ")} 的玩家實體導致了崩潰。\h")
                            Else
                                Results.Add($"遊戲因為玩家實體導致了崩潰。\h")
                            End If
                        Else
                            Results.Add($"遊戲因為實體 {Additional.First} 導致了崩潰。\h")
                        End If
                    Else
                        Results.Add($"遊戲因為下列實體導致了崩潰：{Additional.Join("、"c)}\h")
                    End If
                Case CrashReason.OptiFine與Forge不相容
                    Results.Add("由於 OptiFine 與當前版本的 Forge 不相容，導致了遊戲崩潰。\n\n請前往 OptiFine 官網（https://optifine.net/downloads）檢視 OptiFine 所相容的 Forge 版本，並嚴格按照對應版本重新安裝遊戲。")
                Case CrashReason.ShadersMod與OptiFine同時安裝
                    Results.Add("無需同時安裝 OptiFine 和 Shaders Mod，OptiFine 已經集成了 Shaders Mod 的功能。\n在刪除 Shaders Mod 後，遊戲即可正常執行。")
                Case CrashReason.低版本Forge與高版本Java不相容
                    Results.Add("由於低版本 Forge 與當前 Java 不相容，導致了遊戲崩潰。\n\n請嘗試以下解決方案：\n - 更新 Forge 到 36.2.26 或更高版本\n - 換用版本低於 1.8.0.320 的 Java")
                Case CrashReason.版本Json中存在多個Forge
                    Results.Add("可能由於其他啟動器修改了 Forge 版本，當前版本的檔案存在異常，導致了遊戲崩潰。\n請嘗試重新全新安裝 Forge，而非使用其他啟動器修改 Forge 版本。")
                Case CrashReason.玩家手動觸發除錯崩潰
                    Results.Add("* 事實上，你的遊戲沒有任何問題，這是你自己觸發的崩潰。\n* 你難道沒有更重要的事要做嗎？")
                Case CrashReason.Mod需要Java11
                    Results.Add("你所安裝的部分 Mod 似乎需要使用 Java 11 啟動。\n請在啟動設定的 Java 選擇一項中改用 Java 11，然後再啟動遊戲。\n如果你沒有安裝 Java 11，你可以從網路中下載、安裝一個。")
                Case CrashReason.極短的程式輸出
                    Results.Add($"程式返回了以下資訊：\n{Additional.First}\n\h")
                Case CrashReason.OptiFine導致無法載入世界 'https://www.minecraftforum.net/forums/support/java-edition-support/3051132-exception-ticking-world
                    Results.Add("你所使用的 OptiFine 可能導致了你的遊戲出現問題。\n\n該問題只在特定 OptiFine 版本中出現，你可以嘗試更換 OptiFine 的版本。\h")
                Case CrashReason.顯示卡驅動不支援導致無法設定畫素格式, CrashReason.Intel驅動不相容導致EXCEPTION_ACCESS_VIOLATION, CrashReason.AMD驅動不相容導致EXCEPTION_ACCESS_VIOLATION, CrashReason.Nvidia驅動不相容導致EXCEPTION_ACCESS_VIOLATION, CrashReason.顯示卡不支援OpenGL
                    If LogAll.Contains("hd graphics ") Then
                        Results.Add("你的顯示卡驅動存在問題，或未使用獨立顯示卡，導致遊戲無法正常執行。\n\n如果你的電腦存在獨立顯示卡，請使用獨立顯示卡而非 Intel 核顯啟動 PCL 與 Minecraft。\n如果問題依然存在，請嘗試升級你的顯示卡驅動到最新版本，或回退到出廠版本。\n如果還是不行，還可以嘗試使用 8.0.51 或更低版本的 Java。\h")
                    Else
                        Results.Add("你的顯示卡驅動存在問題，導致遊戲無法正常執行。\n\n請嘗試升級你的顯示卡驅動到最新版本，或回退到出廠版本，然後再啟動遊戲。\n如果還是不行，可以嘗試使用 8.0.51 或更低版本的 Java。\n如果問題依然存在，那麼你可能需要換個更好的顯示卡……\h")
                    End If
                Case CrashReason.材質過大或顯示卡配置不足
                    Results.Add("你所使用的材質解析度過高，或顯示卡配置不足，導致遊戲無法繼續執行。\n\n如果你正在使用高畫質材質，請將它移除。\n如果你沒有使用材質，那麼你可能需要更新顯示卡驅動，或者換個更好的顯示卡……\h")
                Case CrashReason.NightConfig的Bug
                    Results.Add("由於 Night Config 存在問題，導致了遊戲崩潰。\n你可以嘗試安裝 Night Config Fixes 模組，這或許能解決此問題。\h")
                Case CrashReason.光影或資源包導致OpenGL1282錯誤
                    Results.Add("你所使用的光影或材質導致遊戲出現了一些問題……\n\n請嘗試刪除你所新增的這些額外資源。\h")
                Case CrashReason.Mod過多導致超出ID限制
                    Results.Add("你所安裝的 Mod 過多，超出了遊戲的 ID 限制，導致了遊戲崩潰。\n請嘗試安裝 JEID 等修復 Mod，或刪除部分大型 Mod。")
                Case CrashReason.檔案或內容校驗失敗
                    Results.Add("部分檔案或內容校驗失敗，導致遊戲出現了問題。\n\n請嘗試刪除遊戲（包括 Mod）並重新下載，或嘗試在重新下載時使用 VPN。\h")
                Case CrashReason.Forge安裝不完整
                    Results.Add("由於安裝的 Forge 檔案丟失，導致遊戲無法正常執行。\n請重新安裝一次相同版本的 Forge，然後再啟動遊戲。\n在打包遊戲時刪除 libraries 資料夾可能導致此錯誤。\h")
                Case CrashReason.Fabric報錯
                    If Additional.IsSingle Then
                        Results.Add("Fabric 提供了以下錯誤資訊：\n" & Additional.First & "\n\n請根據上述資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。")
                    Else
                        Results.Add("Fabric 可能已經提供了錯誤資訊，請根據錯誤報告中的日誌資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。\h")
                    End If
                Case CrashReason.Mod互不相容
                    If Additional.IsSingle Then
                        Results.Add("你所安裝的 Mod 不相容：\n" & Additional.First & "\n\n請根據上述資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。")
                    Else
                        Results.Add("你所安裝的 Mod 不相容，Mod 載入器可能已經提供了錯誤資訊，請根據錯誤報告中的日誌資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。\h")
                    End If
                Case CrashReason.Mod載入器報錯
                    If Additional.IsSingle Then
                        Results.Add("Mod 載入器提供了以下錯誤資訊：\n" & Additional.First & "\n\n請根據上述資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。")
                    Else
                        Results.Add("Mod 載入器可能已經提供了錯誤資訊，請根據錯誤報告中的日誌資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。\h")
                    End If
                Case CrashReason.Fabric報錯並給出解決方案
                    If Additional.IsSingle Then
                        Results.Add("Fabric 提供了以下解決方案：\n" & Additional.First & "\n\n請根據上述資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。")
                    Else
                        Results.Add("Fabric 可能已經提供瞭解決方案，請根據錯誤報告中的日誌資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。\h")
                    End If
                Case CrashReason.Forge報錯
                    If Additional.IsSingle Then
                        Results.Add("Forge 提供了以下錯誤資訊：\n" & Additional.First & "\n\n請根據上述資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。")
                    Else
                        Results.Add("Forge 可能已經提供了錯誤資訊，請根據錯誤報告中的日誌資訊進行對應處理，如果看不懂英文可以使用翻譯軟體。\h")
                    End If
                Case CrashReason.沒有可用的分析檔案
                    Results.Add("你的遊戲出現了一些問題，但 PCL 未能找到相關記錄檔案，因此無法進行分析。\h")
                Case Else
                    Results.Add("PCL 獲取到了沒有詳細資訊的錯誤原因（" & CrashReasons.First.Key & "），請向 PCL 作者提交反饋以獲取詳情。\h")
            End Select
        Next

        Return Results.Join("\n\n此外，").
                    Replace("\n", vbCrLf).
                    Replace("\h", "").
                    Replace("\e", If(IsHandAnalyze, "", vbCrLf & "你可以檢視錯誤報告瞭解錯誤具體是如何發生的。")).
                    ReplaceLineEndings(vbCrLf).
                    Trim(vbCrLf.ToCharArray) &
                If(Not Results.Any(Function(r) r.EndsWithF("\h")) OrElse IsHandAnalyze, "",
                    vbCrLf & "如果要尋求幫助，請把錯誤報告檔案發給對方，而不是傳送這個視窗的照片或者截圖。" &
                    If(If(PageSetupSystem.IsLauncherNewest(), True), "",
                    vbCrLf & vbCrLf & "此外，你正在使用老版本 PCL，更新 PCL 或許也能解決這個問題。" & vbCrLf & "你可以點選 [設定 → 其他 → 啟動器 → 檢查更新] 更新 PCL。"))
    End Function

End Class

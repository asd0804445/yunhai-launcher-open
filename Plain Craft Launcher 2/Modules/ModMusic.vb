Imports NAudio.Wave

Public Module ModMusic

#Region "播放列表"

    ''' <summary>
    ''' 接下來要播放的音樂檔案路徑。未初始化時為 Nothing。
    ''' </summary>
    Public MusicWaitingList As List(Of String) = Nothing
    ''' <summary>
    ''' 全部音樂檔案路徑。未初始化時為 Nothing。
    ''' </summary>
    Public MusicAllList As List(Of String) = Nothing
    ''' <summary>
    ''' 初始化音樂播放列表。
    ''' </summary>
    ''' <param name="ForceReload">強制全部重新載入列表。</param>
    ''' <param name="PreventFirst">在過載列表時避免讓某項成為第一項。</param>
    Private Sub MusicListInit(ForceReload As Boolean, Optional PreventFirst As String = Nothing)
        If ForceReload Then MusicAllList = Nothing
        Try
            '初始化全部可用音樂列表
            If MusicAllList Is Nothing Then
                MusicAllList = New List(Of String)
                DirectoryUtils.Create(PathExeFolder & "PCL\Musics\")
                For Each File In DirectoryUtils.GetFiles(PathExeFolder & "PCL\Musics\")
                    '資料夾可能會被加入 .ini 資料夾配置檔案、一些亂七八糟的 .jpg 檔案啥的
                    If {"ini", "jpg", "txt", "cfg", "lrc", "db", "png"}.Contains(PathUtils.GetExtension(File)) Then Continue For
                    MusicAllList.Add(File)
                Next
            End If
            '打亂順序播放
            MusicWaitingList = If(Settings.Get(Of Boolean)("UiMusicRandom"), New List(Of String)(MusicAllList).Shuffle().ToList, New List(Of String)(MusicAllList))
            If PreventFirst IsNot Nothing AndAlso MusicWaitingList.FirstOrDefault = PreventFirst Then
                '若需要避免成為第一項的為第一項，則將它放在最後
                MusicWaitingList.RemoveAt(0)
                MusicWaitingList.Add(PreventFirst)
            End If
        Catch ex As Exception
            Logger.Error(ex, "初始化音樂列表失敗")
        End Try
    End Sub
    ''' <summary>
    ''' 獲取下一首播放的音樂路徑並將其從列表中移除。
    ''' 如果沒有，可能會返回 Nothing。
    ''' </summary>
    Private Function DequeueNextMusicAddress() As String
        Dim Result As String
        '初始化，確保存在音樂
        If MusicAllList Is Nothing OrElse Not MusicAllList.Any() OrElse Not MusicWaitingList.Any() Then MusicListInit(False)
        '出列下一個音樂，如果出列結束則生成新列表
        If MusicWaitingList.Any() Then
            Result = MusicWaitingList(0)
            MusicWaitingList.RemoveAt(0)
        Else
            Result = Nothing
        End If
        If Not MusicWaitingList.Any() Then MusicListInit(False, Result)
        Return Result
    End Function

#End Region

#Region "UI 控制"

    ''' <summary>
    ''' 重新整理背景音樂按鈕 UI 與設定頁 UI。
    ''' </summary>
    Private Sub MusicRefreshUI()
        RunInUi(
        Sub()
            Try

                If Not MusicAllList.Any() Then
                    '無背景音樂
                    FrmMain.BtnExtraMusic.Show = False
                Else
                    '有背景音樂
                    FrmMain.BtnExtraMusic.Show = True
                    Dim ToolTipText As String
                    If MusicState = MusicStates.Pause Then
                        FrmMain.BtnExtraMusic.Logo = Logo.IconPlay
                        FrmMain.BtnExtraMusic.LogoScale = 0.8
                        ToolTipText = "已暫停：" & PathUtils.GetFileNameWithoutExtension(MusicCurrent)
                        If MusicAllList.Count > 1 Then
                            ToolTipText += vbCrLf & "左鍵恢復播放，右鍵播放下一曲。"
                        Else
                            ToolTipText += vbCrLf & "左鍵恢復播放，右鍵重新從頭播放。"
                        End If
                    Else
                        FrmMain.BtnExtraMusic.Logo = Logo.IconMusic
                        FrmMain.BtnExtraMusic.LogoScale = 1
                        ToolTipText = "正在播放：" & PathUtils.GetFileNameWithoutExtension(MusicCurrent)
                        If MusicAllList.Count > 1 Then
                            ToolTipText += vbCrLf & "左鍵暫停，右鍵播放下一曲。"
                        Else
                            ToolTipText += vbCrLf & "左鍵暫停，右鍵重新從頭播放。"
                        End If
                    End If
                    FrmMain.BtnExtraMusic.ToolTip = ToolTipText
                    ToolTipService.SetVerticalOffset(FrmMain.BtnExtraMusic, If(ToolTipText.Contains(vbLf), 10, 16))
                End If
                If FrmSetupUI IsNot Nothing Then FrmSetupUI.MusicRefreshUI()

            Catch ex As Exception
                Logger.Error(ex, "重新整理背景音樂 UI 失敗")
            End Try
        End Sub)
    End Sub

    ''' <summary>
    ''' 讓音樂在暫停、播放間切換，並顯示提示文本。
    ''' </summary>
    Public Sub MusicControlPause()
        If MusicNAudio Is Nothing Then
            Hint("音樂播放尚未開始！", HintType.Red)
        Else
            Select Case MusicState
                Case MusicStates.Pause
                    MusicResume()
                Case MusicStates.Play
                    MusicPause()
                Case Else
                    Logger.Warn("音樂目前為停止狀態，已強制嘗試開始播放")
                    MusicRefreshPlay(False)
            End Select
        End If
    End Sub

    ''' <summary>
    ''' 播放下一曲，並顯示提示文本。
    ''' </summary>
    Public Sub MusicControlNext()
        If MusicAllList.IsSingle Then
            MusicStartPlay(MusicCurrent)
            Hint("重新播放：" & PathUtils.GetLastPart(MusicCurrent), HintType.Green)
        Else
            Dim Address As String = DequeueNextMusicAddress()
            If Address Is Nothing Then
                Hint("沒有可以播放的音樂！", HintType.Red)
            Else
                MusicStartPlay(Address)
                Hint("正在播放：" & PathUtils.GetLastPart(Address), HintType.Green)
            End If
        End If
        MusicRefreshUI()
    End Sub

#End Region

#Region "主狀態控制"

    ''' <summary>
    ''' 獲取當前的音樂播放狀態。
    ''' </summary>
    Public ReadOnly Property MusicState As MusicStates
        Get
            If MusicNAudio Is Nothing Then Return MusicStates.Stop
            Select Case MusicNAudio.PlaybackState
                Case 0 'PlaybackState.Stopped
                    Return MusicStates.Stop
                Case 2 'PlaybackState.Paused
                    Return MusicStates.Pause
                Case Else
                    Return MusicStates.Play
            End Select
        End Get
    End Property
    Public Enum MusicStates
        [Stop]
        Play
        Pause
    End Enum

    '過載與開始

    ''' <summary>
    ''' 過載播放列表並嘗試開始播放背景音樂。
    ''' </summary>
    ''' <param name="ShowHint">是否顯示重新整理提示。</param>
    Public Sub MusicRefreshPlay(ShowHint As Boolean, Optional IsFirstLoad As Boolean = False)
        Try

            MusicListInit(True)
            If Not MusicAllList.Any() Then
                If MusicNAudio Is Nothing Then
                    If ShowHint Then Hint("未檢測到可用的背景音樂！", HintType.Red)
                Else
                    MusicNAudio = Nothing
                    If ShowHint Then Hint("背景音樂已清除！", HintType.Green)
                End If
            Else
                Dim Address As String = DequeueNextMusicAddress()
                If Address Is Nothing Then
                    If ShowHint Then Hint("沒有可以播放的音樂！", HintType.Red)
                Else
                    Try
                        MusicStartPlay(Address, IsFirstLoad)
                        If ShowHint Then Hint("背景音樂已重新整理：" & PathUtils.GetLastPart(Address), HintType.Green, False)
                    Catch
                    End Try
                End If
            End If
            MusicRefreshUI()

        Catch ex As Exception
            Logger.Error(ex, "重新整理背景音樂播放失敗")
        End Try
    End Sub
    ''' <summary>
    ''' 開始播放音樂。
    ''' </summary>
    Private Sub MusicStartPlay(Address As String, Optional IsFirstLoad As Boolean = False)
        If Address Is Nothing Then Return
        Logger.Info($"播放開始：{Address}")
        MusicCurrent = Address
        RunInNewThread(Sub() MusicLoop(IsFirstLoad), "Music", ThreadPriority.BelowNormal)
    End Sub

    '播放與暫停

    ''' <summary>
    ''' 暫停音樂播放，返回是否成功切換了狀態。
    ''' </summary>
    Public Function MusicPause() As Boolean
        If MusicState = MusicStates.Play Then
            RunInThread(
            Sub()
                Logger.Info("已暫停播放")
                MusicNAudio?.Pause()
                MusicRefreshUI()
            End Sub)
            Return True
        Else
            Logger.Info($"無需暫停播放，當前狀態為 {MusicState}")
            Return False
        End If
    End Function
    ''' <summary>
    ''' 繼續音樂播放，返回是否成功切換了狀態。
    ''' </summary>
    Public Function MusicResume() As Boolean
        If MusicState = MusicStates.Play OrElse Not MusicAllList.Any() Then
            Logger.Info($"無需繼續播放，當前狀態為 {MusicState}")
            Return False
        Else
            RunInThread(
            Sub()
                Logger.Info("已恢復播放")
                Try
                    MusicNAudio?.Play()
                Catch 'https://github.com/Meloong-Git/PCL/pull/5415#issuecomment-2751135223
                    MusicNAudio?.Stop()
                    MusicNAudio?.Play()
                End Try
                MusicRefreshUI()
            End Sub)
            Return True
        End If
    End Function

#End Region

    ''' <summary>
    ''' 當前正在播放的 WaveOutEvent。
    ''' 如果為它賦了類別，則會沒有必要地載入 NAudio.dll。
    ''' </summary>
    Public MusicNAudio = Nothing
    ''' <summary>
    ''' 當前播放的音樂地址。
    ''' </summary>
    Private MusicCurrent As String = ""

    ''' <summary>
    ''' 在 MusicUuid 不變的前提下，持續播放某地址的音樂，且在播放結束後隨機播放下一曲。
    ''' </summary>
    Private Sub MusicLoop(Optional IsFirstLoad As Boolean = False)
        Dim CurrentWave As WaveOutEvent = Nothing
        Dim Reader As WaveStream = Nothing
        Try
            '開始播放
            CurrentWave = New WaveOutEvent()
            MusicNAudio = CurrentWave
            CurrentWave.DeviceNumber = -1
            Try
                Reader = New AudioFileReader(MusicCurrent)
            Catch ex As Exception
                Logger.Warn(ex, "使用 AudioFileReader 載入音訊檔案失敗，換用 MediaFoundationReader 重試")
                Reader = New MediaFoundationReader(MusicCurrent)
            End Try
            CurrentWave.Init(Reader)
            CurrentWave.Play()
            '第一次開啟的暫停
            If IsFirstLoad AndAlso Not Settings.Get(Of Boolean)("UiMusicAuto") Then CurrentWave.Pause()
            MusicRefreshUI()
            '停止條件：播放完畢或變化
            Dim PreviousVolume = 0
            While CurrentWave.Equals(MusicNAudio) AndAlso Not CurrentWave.PlaybackState = PlaybackState.Stopped
                If Settings.Get(Of Integer)("UiMusicVolume") <> PreviousVolume Then
                    '更新音量
                    PreviousVolume = Settings.Get(Of Integer)("UiMusicVolume")
#Disable Warning BC40008 '型別或成員已過時
                    CurrentWave.Volume = PreviousVolume / 1000
#Enable Warning BC40008 '型別或成員已過時
                End If
                '更新進度條
                Dim Percent = Reader.CurrentTime.TotalMilliseconds / Reader.TotalTime.TotalMilliseconds
                RunInUi(Sub() FrmMain.BtnExtraMusic.Progress = Percent)
                Thread.Sleep(100)
            End While
            '當前音樂已播放結束，繼續下一曲
            If CurrentWave.PlaybackState = PlaybackState.Stopped AndAlso MusicAllList.Any Then MusicStartPlay(DequeueNextMusicAddress)
        Catch ex As Exception
            Logger.Warn(ex, $"播放音樂出現內部錯誤（{MusicCurrent}）")
            If TypeOf ex Is NAudio.MmException AndAlso ex.Message.Contains("AlreadyAllocated") Then
                Hint("你的音訊裝置正被其他程式佔用。請在關閉佔用的程式後重啟 PCL，才能恢復音樂播放功能！", HintType.Red)
                Thread.Sleep(1000000000)
            End If
            If TypeOf ex Is NAudio.MmException AndAlso (ex.Message.Contains("NoDriver") OrElse ex.Message.Contains("BadDeviceId")) Then
                Hint("由於音訊裝置變更，音樂播放功能在重啟 PCL 後才能恢復！", HintType.Red)
                Thread.Sleep(1000000000)
            End If
            If Not (MusicCurrent.EndsWithF(".wav", True) OrElse MusicCurrent.EndsWithF(".mp3", True) OrElse MusicCurrent.EndsWithF(".flac", True)) OrElse
                ex.Message.Contains("0xC00D36C4") Then '#5096：不支援給定的 URL 的位元組流型別。 (異常來自 HRESULT:0xC00D36C4)
                Hint("播放音樂失敗（" & PathUtils.GetLastPart(MusicCurrent) & "）：PCL 可能不支援此音樂格式，請將格式轉換為 .wav、.mp3 或 .flac 後再試", HintType.Red)
            Else
                Logger.Error(ex, $"播放音樂失敗（{PathUtils.GetLastPart(MusicCurrent)}）", LogBehavior.Toast)
            End If
            '將播放錯誤的音樂從列表中移除
            MusicAllList.Remove(MusicCurrent)
            MusicWaitingList.Remove(MusicCurrent)
            MusicRefreshUI()
            '等待 2 秒後繼續播放
            Thread.Sleep(2000)
            If TypeOf ex Is FileNotFoundException Then
                MusicRefreshPlay(True, IsFirstLoad)
            Else
                MusicStartPlay(DequeueNextMusicAddress(), IsFirstLoad)
            End If
        Finally
            If CurrentWave IsNot Nothing Then CurrentWave.Dispose()
            If Reader IsNot Nothing Then Reader.Dispose()
            MusicRefreshUI()
        End Try
    End Sub

End Module

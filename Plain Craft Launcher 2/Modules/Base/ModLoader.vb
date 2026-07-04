Public Module ModLoader

    '各類載入器
    ''' <summary>
    ''' 載入器的統一基類。
    ''' </summary>
    Public MustInherit Class LoaderBase
        Implements ILoadingTrigger

        Public ReadOnly Property IsLoader As Boolean = True Implements ILoadingTrigger.IsLoader

        '基礎屬性
        ''' <summary>
        ''' 載入器的標識編號。
        ''' </summary>
        Public Uuid As Integer = GetUuid()
        ''' <summary>
        ''' 載入器的名稱。
        ''' </summary>
        Public Name As String = "未命名任務 " & Uuid & "#"
        ''' <summary>
        ''' 用於狀態改變檢測的同步鎖。
        ''' </summary>
        Public ReadOnly LockState As New Object
        ''' <summary>
        ''' 父載入器。
        ''' </summary>
        Public Parent As LoaderBase = Nothing
        ''' <summary>
        ''' 最上級的載入器。
        ''' </summary>
        Public ReadOnly Property RealParent As LoaderBase
            Get
                Try
                    RealParent = Parent
                    While RealParent IsNot Nothing AndAlso RealParent.Parent IsNot Nothing
                        RealParent = RealParent.Parent
                    End While
                Catch ex As Exception
                    Logger.Error(ex, $"獲取父載入器失敗（{Name}）")
                    Return Nothing
                End Try
            End Get
        End Property

        Public Overridable Sub InitParent(Parent As LoaderBase)
            Me.Parent = Parent
        End Sub

        '事件

        ''' <summary>
        ''' 當狀態改變時，在工作執行緒觸發程式碼。在新增事件後，必須將 HasOnStateChangedThread 設為 True。
        ''' </summary>
        Public Event OnStateChangedThread(Loader As LoaderBase, NewState As LoadState, OldState As LoadState)
        Public HasOnStateChangedThread As Boolean = False

        ''' <summary>
        ''' 當狀態改變時，在 UI 執行緒觸發程式碼。
        ''' </summary>
        Public Event OnStateChangedUi(Loader As LoaderBase, NewState As LoadState, OldState As LoadState)
        ''' <summary>
        ''' 簡易的在 UI 執行緒新增觸發事件的方式。主要用於在新建 Loader 時直接使用 With 繫結事件，以及進行老程式碼相容。
        ''' </summary>
        Public WriteOnly Property OnStateChanged As Action(Of LoaderBase)
            Set(value As Action(Of LoaderBase))
                AddHandler OnStateChangedUi, Sub(Loader As LoaderBase, NewState As LoadState, OldState As LoadState) value(Loader)
            End Set
        End Property

        ''' <summary>
        ''' 在載入器目標事件執行完成，載入器狀態即將變為 Finish 時呼叫。可以視為擴充套件載入器目標事件。
        ''' </summary>
        Public Event PreviewFinish(Loader As LoaderBase)
        Protected Sub RaisePreviewFinish()
            RaiseEvent PreviewFinish(Me)
        End Sub

        '狀態監控
        ''' <summary>
        ''' 載入器的狀態。
        ''' </summary>
        Public Property State As LoadState
            Get
                Return _State
            End Get
            Set(value As LoadState)
                If _State = value Then Return
                Dim OldState = _State
                If value = LoadState.Finished AndAlso Settings.Get(Of Boolean)("SystemDebugDelay") Then Thread.Sleep(RandomInteger(100, 2000))
                _State = value
                Logger.Log($"載入器 {Name} 狀態改變：{value}", If(value = LoadState.Failed, LogLevel.Error, LogLevel.Info))
                '實現 ILoadingTrigger 介面與 OnStateChanged 回撥
                RunInUi(
                Sub()
                    Select Case value
                        Case LoadState.Loading
                            LoadingState = MyLoading.MyLoadingState.Run
                        Case LoadState.Failed
                            LoadingState = MyLoading.MyLoadingState.Error
                        Case Else
                            LoadingState = MyLoading.MyLoadingState.Stop
                    End Select
                    RaiseEvent OnStateChangedUi(Me, value, OldState)
                End Sub)
                If HasOnStateChangedThread Then RunInThread(Sub() RaiseEvent OnStateChangedThread(Me, value, OldState))
            End Set
        End Property
        Private _State As LoadState = LoadState.Waiting
        Public Property LoadingState As MyLoading.MyLoadingState Implements ILoadingTrigger.LoadingState
            Get
                Return _LoadingState
            End Get
            Set(value As MyLoading.MyLoadingState)
                If _LoadingState = value Then Return
                Dim OldState = _LoadingState
                _LoadingState = value
                RaiseEvent LoadingStateChanged(value, OldState)
            End Set
        End Property
        Private _LoadingState As MyLoading.MyLoadingState = MyLoading.MyLoadingState.Stop
        Public Event LoadingStateChanged(NewState As MyLoading.MyLoadingState, OldState As MyLoading.MyLoadingState) Implements ILoadingTrigger.LoadingStateChanged
        ''' <summary>
        ''' 若載入器出錯，可提供給外部參考的異常。
        ''' </summary>
        Public Property [Error] As Exception = Nothing
        ''' <summary>
        ''' 使用 LoaderCombo 載入時，該任務是否會阻礙後續任務的進行。
        ''' </summary>
        Public Block As Boolean = True
        ''' <summary>
        ''' 該載入器是否顯示在列表中。
        ''' </summary>
        Public Show As Boolean = True
        ''' <summary>
        ''' 當前載入器是否由 IsForceRestart 強制調起。
        ''' 這個屬性自身不會幹任何事，而是提供給載入器執行的函式，使得載入器呼叫另一個載入器時，可以繼承強制重啟屬性。
        ''' </summary>
        Public IsForceRestarting As Boolean = False

        '進度監控
        ''' <summary>
        ''' 載入器的執行進度，為 0 至 1 的小數。
        ''' </summary>
        Public Overridable Property Progress As Double
            Get
                Select Case State
                    Case LoadState.Waiting
                        Return 0
                    Case LoadState.Loading
                        Return If(_Progress = -1, 0, _Progress)
                    Case Else
                        Return 1
                End Select
            End Get
            Set(value As Double)
                If _Progress = value Then Return
                Dim OldValue = _Progress
                _Progress = value
                RaiseEvent ProgressChanged(value, OldValue)
            End Set
        End Property
        Private _Progress As Double = -1
        Public Event ProgressChanged(NewProgress As Double, OldProgress As Double) Implements ILoadingTrigger.ProgressChanged
        ''' <summary>
        ''' 計算總進度時的權重。它應該為預計時間（秒）。
        ''' </summary>
        Public Property ProgressWeight As Double = 1

        '狀態變化
        Public MustOverride Sub Start(Optional Input As Object = Nothing, Optional IsForceRestart As Boolean = False)
        Public MustOverride Sub Interrupt()
        Public MustOverride Sub Failed(Ex As Exception)

        '等待結束
        Public Const WaitForExitTimeoutMessage As String = "等待載入器執行超時。"

        ''' <summary>
        ''' 無限期地等待載入器完成，直到結束或丟擲異常。若載入器尚未開始，則會開始執行。
        ''' </summary>
        Public Sub WaitForExit(Optional Input As Object = Nothing, Optional LoaderToSyncProgress As LoaderBase = Nothing, Optional IsForceRestart As Boolean = False)
            Start(Input, IsForceRestart)
            Do While State = LoadState.Loading
                If LoaderToSyncProgress IsNot Nothing Then LoaderToSyncProgress.Progress = Progress
                Thread.Sleep(10)
            Loop
            If State = LoadState.Finished Then
                Return
            ElseIf State = LoadState.Interrupted Then
                Throw New ThreadInterruptedException("載入器執行已中斷。")
            ElseIf IsNothing([Error]) Then
                Throw New Exception("未知錯誤！")
            Else
                Throw New Exception([Error].Message, [Error]) '保留呼叫堆疊，同時不影響資訊輸出與單元測試
            End If
        End Sub
        ''' <summary>
        ''' 等待載入器完成，直到結束、丟擲異常或超時。若載入器尚未開始，則會開始執行。
        ''' </summary>
        ''' <param name="Timeout">等待的超時時間，以毫秒為單位。</param>
        ''' <param name="TimeoutMessage">若執行超時，將會丟擲的異常資訊。</param>
        Public Sub WaitForExitTime(Timeout As Integer, Optional Input As Object = Nothing, Optional TimeoutMessage As String = WaitForExitTimeoutMessage, Optional LoaderToSyncProgress As Object = Nothing, Optional IsForceRestart As Boolean = False)
            Start(Input, IsForceRestart)
            Do While State = LoadState.Loading
                If LoaderToSyncProgress IsNot Nothing Then LoaderToSyncProgress.Progress = Progress
                Thread.Sleep(10)
                Timeout -= 10
                If Timeout < 0 Then Throw New TimeoutException(TimeoutMessage)
            Loop
            If State = LoadState.Finished Then
                Return
            ElseIf State = LoadState.Interrupted Then
                Throw New ThreadInterruptedException("載入器執行已中斷。")
            ElseIf IsNothing([Error]) Then
                Throw New Exception("未知錯誤！")
            Else
                Throw [Error]
            End If
        End Sub

        '相同過載
        Public Overrides Function Equals(obj As Object) As Boolean
            Dim base = TryCast(obj, LoaderBase)
            Return base IsNot Nothing AndAlso Uuid = base.Uuid
        End Function

    End Class
    ''' <summary>
    ''' 用於非同步執行並監控單一函式的載入器。
    ''' </summary>
    Public Class LoaderTask(Of TIn, TOut)
        Inherits LoaderBase

        '執行緒設定
        Protected Friend ThreadPriority As ThreadPriority
        '執行事件
        Protected Friend LoadDelegate As Action(Of LoaderTask(Of TIn, TOut))
        Protected Friend InputDelegate As Func(Of Object)
        '狀態指示
        ''' <summary>
        ''' 當前執行執行緒是否應當中斷。只應用在載入器的工作執行緒中判斷，不可跨執行緒呼叫。
        ''' </summary>
        Public ReadOnly Property IsInterrupted As Boolean
            Get
                Return IsInterruptedWithThread(Thread.CurrentThread)
            End Get
        End Property
        ''' <summary>
        ''' 當前執行執行緒是否應當中斷。需要手動提供載入器執行緒，用於需要跨執行緒檢查的情況。
        ''' </summary>
        Public Function IsInterruptedWithThread(Thread As Thread) As Boolean
            Return LastRunningThread Is Nothing OrElse Not ReferenceEquals(Thread, LastRunningThread) OrElse State = LoadState.Interrupted
        End Function
        ''' <summary>
        ''' 在輸入相同時使用原有結果的超時，單位為毫秒。
        ''' </summary>
        Public ReloadTimeout As Integer = -1
        ''' <summary>
        ''' 上次完成載入時的時間。
        ''' </summary>
        Public LastFinishedTime As Long = 0
        ''' <summary>
        ''' 最後一次執行載入器的執行緒。可能為 Nothing，或執行緒已結束。
        ''' </summary>
        Public LastRunningThread As Thread = Nothing
        '輸入輸出
        Public Input As TIn = Nothing
        Public Output As TOut = Nothing

        '獲取輸入
        Public Function StartGetInput(Optional Input As TIn = Nothing, Optional InputDelegate As Func(Of TIn) = Nothing) As TIn 'InputDelegate 引數存在匿名呼叫
            If InputDelegate Is Nothing Then InputDelegate = Me.InputDelegate
            Dim NewInput As TIn = Nothing '若 InputType 不能為 Nothing，則會導致 Input Is Nothing 永遠失敗，因此需要額外判斷
            If (Input Is Nothing OrElse (NewInput IsNot Nothing AndAlso Input.Equals(NewInput))) AndAlso InputDelegate IsNot Nothing Then
                RunInUiWait(Sub() Input = InputDelegate())
            End If
            Return Input
        End Function
        '程式碼執行
        Public Function ShouldStart(ByRef Input As TIn, Optional IsForceRestart As Boolean = False, Optional IgnoreReloadTimeout As Boolean = False) As Boolean
            '獲取輸入
            Try
                Input = StartGetInput(Input)
            Catch ex As Exception
                Logger.Error(ex, $"載入輸入獲取失敗（{Name}）", LogBehavior.Toast)
                [Error] = ex
                SyncLock LockState
                    State = LoadState.Failed
                End SyncLock
            End Try
            '檢驗輸入以確定情況
            If IsForceRestart Then Return True '強制要求重啟
            If ((Input Is Nothing) <> (Me.Input Is Nothing)) OrElse (Input IsNot Nothing AndAlso Not Input.Equals(Me.Input)) Then Return True '輸入不同

            If (State = LoadState.Loading OrElse State = LoadState.Finished) AndAlso '正在載入或已結束…
               (IgnoreReloadTimeout OrElse ReloadTimeout = -1 OrElse
               LastFinishedTime = 0 OrElse GetTimeMs() - LastFinishedTime < ReloadTimeout) Then '…且沒有超時…
                Return False '…則不重試
            Else
                Return True '否則需要重啟
            End If
        End Function
        Public Overrides Sub Start(Optional Input As Object = Nothing, Optional IsForceRestart As Boolean = False)
            '確認是否開始載入
            If ShouldStart(Input, IsForceRestart) Then
                '輸入不同或失敗，開始載入
                If State = LoadState.Loading Then TriggerThreadInterrupt()
                Me.Input = Input
                SyncLock LockState
                    State = LoadState.Loading
                    Progress = -1
                End SyncLock
            Else
                Return
            End If

            LastRunningThread = New Thread(
            Sub()
                Try
                    IsForceRestarting = IsForceRestart
                    Logger.Trace(Function() $"載入執行緒 {Name} ({Thread.CurrentThread.ManagedThreadId}) 已{If(IsForceRestarting, "強制", "")}啟動")
                    LoadDelegate(Me)
                    If IsInterrupted Then
                        Logger.Warn($"載入執行緒 {Name} ({Thread.CurrentThread.ManagedThreadId}) 已中斷但執行緒正常執行至結束，輸出被棄用（最新執行緒：{If(LastRunningThread Is Nothing, -1, LastRunningThread.ManagedThreadId)}）")
                        Return
                    End If
                    Logger.Trace(Function() $"載入執行緒 {Name} ({Thread.CurrentThread.ManagedThreadId}) 已完成")
                    RaisePreviewFinish()
                    State = LoadState.Finished
                    LastFinishedTime = GetTimeMs() '未中斷，本次輸出有效
                Catch ex As CancelledException
                    Logger.Trace(ex, $"載入執行緒 {Name} ({Thread.CurrentThread.ManagedThreadId}) 已觸發取消中斷，已完成 {Math.Round(Progress * 100)}%")
                    If Not IsInterrupted Then State = LoadState.Interrupted
                Catch ex As ThreadInterruptedException
                    Logger.Trace(ex, $"載入執行緒 {Name} ({Thread.CurrentThread.ManagedThreadId}) 已觸發執行緒中斷，已完成 {Math.Round(Progress * 100)}%")
                    '如果執行緒是因為判斷到 IsInterrupted 而提前中止，則代表已有新執行緒被重啟，此時不應當改為 Interrupted
                    '如果執行緒是在沒有 IsInterrupted 時手動引發了 ThreadInterruptedException，則代表沒有重啟執行緒，這通常代表使用者手動取消，應當改為 Interrupted
                    If Not IsInterrupted Then State = LoadState.Interrupted
                Catch ex As Exception
                    Failed(ex)
                End Try
            End Sub) With {.Name = "L/" & Name, .Priority = ThreadPriority}
            Try
                LastRunningThread.Start() '不能使用 RunInNewThread，否則在函式返回前執行緒就會執行完，導致誤判 IsInterrupted
            Catch ex As ThreadStateException '若遇到偶發的 “執行緒正在執行或被終止”，則等待後重試
                Thread.Sleep(500)
                LastRunningThread.Start()
            End Try
        End Sub
        Public Overrides Sub Failed(ex As Exception)
            [Error] = ex
            SyncLock LockState
                If IsInterrupted OrElse State >= LoadState.Finished Then Return
                State = LoadState.Failed
            End SyncLock
            Logger.Warn(ex, $"載入執行緒 {Name} ({Thread.CurrentThread.ManagedThreadId}) 出錯，已完成 {Math.Round(Progress * 100)}%")
            TriggerThreadInterrupt()
        End Sub
        Public Overrides Sub Interrupt()
            SyncLock LockState
                If State <> LoadState.Loading Then Return
                State = LoadState.Interrupted
            End SyncLock
            TriggerThreadInterrupt()
        End Sub
        Private Sub TriggerThreadInterrupt()
            If LastRunningThread Is Nothing Then Return
            If LastRunningThread.IsAlive Then
                LastRunningThread.Interrupt()
                Logger.Trace(Function() $"載入執行緒 {Name} ({LastRunningThread.ManagedThreadId}) 已中斷")
            End If
            LastRunningThread = Nothing
        End Sub

        Public Sub New()
            '僅僅是為了避免一些智障報錯（繼承類必須重寫 New 的情況）
        End Sub
        Public Sub New(Name As String, LoadDelegate As Action(Of LoaderTask(Of TIn, TOut)), Optional InputDelegate As Func(Of TIn) = Nothing, Optional Priority As ThreadPriority = ThreadPriority.Normal)
            Me.Name = Name
            Me.LoadDelegate = LoadDelegate
            Me.InputDelegate = InputDelegate
            ThreadPriority = Priority
        End Sub

    End Class
    ''' <summary>
    ''' 支援多個載入器連續運作的複合載入器。
    ''' </summary>
    Public Class LoaderCombo(Of InputType)
        Inherits LoaderBase

        Public Overrides Property Progress() As Double
            Get
                Select Case State
                    Case LoadState.Waiting
                        Return 0
                    Case LoadState.Loading
                        Dim Total As Double = 0, Finished As Double = 0
                        For Each Loader In Loaders
                            Total += Loader.ProgressWeight
                            Finished += Loader.ProgressWeight * Loader.Progress
                        Next
                        If Total = 0 Then Return 0
                        Return Finished / Total
                    Case Else
                        Return 1
                End Select
            End Get
            Set(value As Double)
                Throw New Exception("多重載入器不支援設定進度")
            End Set
        End Property

        Public Loaders As New List(Of LoaderBase)
        Public Input As InputType
        Public Sub New(Name As String, Loaders As IEnumerable(Of LoaderBase))
            Me.Loaders.Clear()
            For Each Loader As LoaderBase In Loaders
                If Loader IsNot Nothing Then
                    Me.Loaders.Add(Loader)
                    AddHandler Loader.OnStateChangedThread, AddressOf SubTaskStateChanged
                    Loader.HasOnStateChangedThread = True
                End If
            Next
            InitParent(Nothing)
            Me.Name = Name
        End Sub
        Public Overrides Sub InitParent(Parent As LoaderBase)
            Me.Parent = Parent
            For Each Loader In Loaders
                Loader.InitParent(Me)
            Next
        End Sub
        Public Overrides Sub Start(Optional Input As Object = Nothing, Optional IsForceRestart As Boolean = False)
            IsForceRestarting = IsForceRestart
            '改變狀態
            SyncLock LockState
                If State = LoadState.Loading Then
                    Return
                Else
                    State = LoadState.Loading
                End If
            End SyncLock
            '啟動載入
            Me.Input = Input
            If IsForceRestart Then
                For Each Loader In Loaders
                    Loader.State = LoadState.Waiting
                Next
            End If
            RunInThread(AddressOf Update)
        End Sub
        Public Overrides Sub Interrupt()
            '改變狀態
            SyncLock LockState
                If State = LoadState.Loading OrElse State = LoadState.Waiting Then
                    State = LoadState.Interrupted
                Else
                    Return
                End If
            End SyncLock
            RunInThread(
            Sub()
                '中斷載入器
                For Each Loader In Loaders
                    Loader.Interrupt()
                Next
            End Sub)
        End Sub
        Public Overrides Sub Failed(Ex As Exception)
            [Error] = Ex '先設定錯誤再調整狀態，防止父載入器獲取不到異常
            SyncLock LockState
                If State >= LoadState.Finished Then Return
                State = LoadState.Failed
            End SyncLock
            For Each Loader In Loaders
                Loader.Interrupt()
            Next
            FrmMain.BtnExtraDownload.ShowRefresh()
        End Sub

        ''' <summary>
        ''' 子任務狀態變更。
        ''' </summary>
        Private Sub SubTaskStateChanged(Loader As LoaderBase, NewState As LoadState, OldState As LoadState)
            Select Case NewState
                Case LoadState.Loading
                    '開始，啥都不幹
                Case LoadState.Waiting
                    '子載入器可能由於外部輸入改變而暫時變為 Waiting，之後會立即重新啟動
                    '所以啥都不幹就行
                Case LoadState.Finished
                    '正常結束，觸發重新整理
                    Update()
                Case LoadState.Interrupted
                    '被中斷，這個任務也中斷
                    Interrupt()
                Case LoadState.Failed
                    '完蛋，出錯了
                    Failed(New Exception(Loader.Name & "失敗", Loader.Error))
            End Select
        End Sub
        ''' <summary>
        ''' 觸發一次更新，以啟動新載入器或完成。
        ''' </summary>
        Private Sub Update()
            If State = LoadState.Finished OrElse State = LoadState.Failed OrElse State = LoadState.Interrupted Then Return
            Dim IsFinished As Boolean = True
            Dim Blocked As Boolean = False
            Dim Input As Object = Me.Input
            For Each Loader In Loaders
                Select Case Loader.State
                    Case LoadState.Finished
                        '檢查是否需要重啟
                        If Loader.GetType.Name.StartsWithF("LoaderTask") Then '型別名後面帶有泛型，必須用 StartsWith
                            If CType(Loader, Object).ShouldStart(If(Input IsNot Nothing AndAlso Loader.GetType.GenericTypeArguments.First Is Input.GetType, Input, Nothing), IgnoreReloadTimeout:=True) Then
                                Logger.Info($"由於輸入條件變更，重啟已完成的載入器 {Loader.Name}")
                                GoTo Restart
                            End If
                            '更新下一個載入器的輸入
                            Input = CType(Loader, Object).Output
                        End If
                        '如果不讓繼續啟動，且已有載入器正在載入中，就不繼續啟動
                        If Loader.Block AndAlso Not IsFinished Then Blocked = True
                    Case LoadState.Loading
                        '檢查是否需要重啟
                        If Loader.GetType.Name.StartsWithF("LoaderTask") Then
                            If CType(Loader, Object).ShouldStart(If(Input IsNot Nothing AndAlso Loader.GetType.GenericTypeArguments.First Is Input.GetType, Input, Nothing), IgnoreReloadTimeout:=True) Then
                                Logger.Warn($"由於輸入條件變更，重啟進行中的載入器 {Loader.Name}")
                                GoTo Restart
                            End If
                        End If
                        '已經有正在載入中的了，不需要再啟動了
                        IsFinished = False
                        Blocked = True
                    Case Else
Restart:
                        '未啟動，則啟動載入器
                        IsFinished = False
                        If Blocked Then Continue For
                        If Input IsNot Nothing Then
                            '若輸入型別與下一個載入器相同才繼續
                            Dim LoaderType As String = Loader.GetType.Name
                            If LoaderType.StartsWithF("LoaderTask") OrElse LoaderType.StartsWithF("LoaderCombo") Then
                                Loader.Start(If(Loader.GetType.GenericTypeArguments.First Is Input.GetType, Input, Nothing), IsForceRestarting)
                            ElseIf LoaderType.StartsWithF("LoaderDownload") Then
                                Loader.Start(If(TypeOf Input Is List(Of NetFile), Input, Nothing), IsForceRestarting)
                            Else
                                Throw New Exception("未知的載入器型別（" & LoaderType & "）")
                            End If
                        Else
                            Loader.Start(IsForceRestart:=IsForceRestarting)
                        End If
                        '阻止繼續
                        If Loader.Block Then Blocked = True
                End Select
            Next
            If IsFinished Then
                '順利完成，賊棒
                RaisePreviewFinish()
                State = LoadState.Finished
                FrmMain.BtnExtraDownload.ShowRefresh()
            End If
        End Sub

        ''' <summary>
        ''' 獲得最底層的，應被顯示給使用者的載入器列表，並追加於 List。
        ''' </summary>
        Public Shared Sub GetLoaderList(Loader As Object, ByRef List As List(Of LoaderBase), Optional RequireShow As Boolean = True)
            For Each SubLoader In Loader.Loaders
                If SubLoader.Show OrElse Not RequireShow Then List.Add(SubLoader)
                If SubLoader.GetType.Name.StartsWithF("LoaderCombo") Then GetLoaderList(SubLoader, List)
            Next
        End Sub
        ''' <summary>
        ''' 獲得最底層的，應被顯示給使用者的載入器列表，並追加於 List。
        ''' </summary>
        Public Sub GetLoaderList(ByRef List As List(Of LoaderBase), Optional RequireShow As Boolean = True)
            GetLoaderList(Me, List, RequireShow)
        End Sub
        ''' <summary>
        ''' 獲得最底層的，應被顯示給使用者的載入器列表。
        ''' </summary>
        Public Function GetLoaderList(Optional RequireShow As Boolean = True) As List(Of LoaderBase)
            Dim List As New List(Of LoaderBase)
            GetLoaderList(List, RequireShow)
            Return List
        End Function

    End Class

    '工作列進度條
    Public LoaderTaskbar As New ConcurrentList(Of LoaderBase)
    Public LoaderTaskbarProgress As Double = 0 '平滑後的進度
    Private LoaderTaskbarProgressLast As Shell.TaskbarItemProgressState = Shell.TaskbarItemProgressState.None

    Public Sub LoaderTaskbarAdd(Of T)(Loader As LoaderCombo(Of T))
        If FrmSpeedLeft IsNot Nothing Then FrmSpeedLeft.TaskRemove(Loader)
        LoaderTaskbar.Add(Loader)
        Logger.Info($"{Loader.Name} 已加入任務列表")
    End Sub
    Public Sub LoaderTaskbarProgressRefresh()
        Try
            Dim NewState As Shell.TaskbarItemProgressState
            Dim NewProgress As Double = LoaderTaskbarProgressGet()
            '若單個任務已中止，或全部任務已完成，則重新整理並移除
            For Each Task In LoaderTaskbar
                If LoaderTaskbar.All(Function(l) l.State <> LoadState.Loading) OrElse
                   (Task.State = LoadState.Waiting OrElse Task.State = LoadState.Interrupted) Then
                    FrmSpeedLeft?.TaskRefresh(Task)
                    LoaderTaskbar.Remove(Task)
                    Logger.Info($"{Task.Name} 已移出任務列表")
                End If
            Next
            '更新平滑後的進度
            If NewProgress <= 0 OrElse NewProgress >= 1 OrElse LoaderTaskbarProgress > NewProgress Then
                LoaderTaskbarProgress = NewProgress
            Else
                LoaderTaskbarProgress = LoaderTaskbarProgress * 0.9 + NewProgress * 0.1
            End If
            RunInUi(Sub() FrmMain.BtnExtraDownload.Progress = LoaderTaskbarProgress)
            '更新工作列資訊
            If Not LoaderTaskbar.Any() OrElse LoaderTaskbarProgress = 1 Then
                NewState = Shell.TaskbarItemProgressState.None
            ElseIf LoaderTaskbarProgress < 0.015 Then
                NewState = Shell.TaskbarItemProgressState.Indeterminate
            Else
                NewState = Shell.TaskbarItemProgressState.Normal
                FrmMain.TaskbarItemInfo.ProgressValue = LoaderTaskbarProgress
            End If
            If LoaderTaskbarProgressLast <> NewState Then
                LoaderTaskbarProgressLast = NewState
                FrmMain.TaskbarItemInfo.ProgressState = NewState
                FrmMain.BtnExtraDownload.ShowRefresh()
            End If
        Catch ex As Exception
            Logger.Error(ex, "重新整理工作列進度顯示失敗")
        End Try
    End Sub
    Public Function LoaderTaskbarProgressGet() As Double
        Try
            If Not LoaderTaskbar.Any Then Return 1
            Return LoaderTaskbar.Select(Function(l) l.Progress).Average().Clamp(0, 1)
        Catch ex As Exception
            Logger.Error(ex, "獲取工作列進度出錯")
            Return 0.5
        End Try
    End Function

    '資料夾重新整理類委託
    Private LoaderFolderDictionary As New Dictionary(Of LoaderBase, LoaderFolderDictionaryEntry)
    Private Structure LoaderFolderDictionaryEntry
        Public LastCheckTime As Date?
        Public FolderPath As String
        Public Overrides Function Equals(obj As Object) As Boolean
            If TypeOf obj IsNot LoaderFolderDictionaryEntry Then Return False
            Dim entry = DirectCast(obj, LoaderFolderDictionaryEntry)
            Return EqualityComparer(Of Date?).Default.Equals(LastCheckTime, entry.LastCheckTime) AndAlso
                   FolderPath = entry.FolderPath
        End Function
    End Structure
    Public Enum LoaderFolderRunType
        RunOnUpdated
        ForceRun
        UpdateOnly
    End Enum
    ''' <summary>
    ''' 執行以資料夾檢測作為輸入的載入器。載入器需以資料夾路徑為輸入值。
    ''' 返回是否執行了載入器。
    ''' </summary>
    ''' <param name="ExtraPath">用於檢查資料夾修改的額外路徑。該路徑不會傳入載入器。</param>
    Public Function LoaderFolderRun(Loader As LoaderBase, FolderPath As String, Type As LoaderFolderRunType, Optional MaxDepth As Integer = 0, Optional ExtraPath As String = "", Optional WaitForExit As Boolean = False) As Boolean
        Dim Value As New LoaderFolderDictionaryEntry With {.FolderPath = FolderPath & ExtraPath, .LastCheckTime = Nothing}
        Try
            '獲取資料
            Dim FolderInfo = DirectoryUtils.GetInfo(FolderPath & ExtraPath)
            Value.LastCheckTime = If(FolderInfo.Exists, GetActualLastWriteTimeUtc(FolderInfo, MaxDepth), DirectCast(Nothing, Date?))
            '如果已經檢查過，則跳過
            If Type = LoaderFolderRunType.RunOnUpdated AndAlso LoaderFolderDictionary.ContainsKey(Loader) Then
                If FolderInfo.Exists Then
                    If LoaderFolderDictionary(Loader).LastCheckTime IsNot Nothing AndAlso
                       Value.Equals(LoaderFolderDictionary(Loader)) Then Return False
                Else
                    If LoaderFolderDictionary(Loader).LastCheckTime Is Nothing Then Return False
                End If
            End If
        Catch ex As Exception
            Logger.Warn(ex, "資料夾載入器啟動檢測出錯")
        End Try
        '寫入檢查資料
        LoaderFolderDictionary(Loader) = Value
        '開始檢查
        If Type = LoaderFolderRunType.UpdateOnly Then Return False
        If WaitForExit Then
            Loader.WaitForExit(FolderPath, IsForceRestart:=True)
        Else
            Loader.Start(FolderPath, IsForceRestart:=True)
        End If
        Return True
    End Function
    Private Function GetActualLastWriteTimeUtc(FolderInfo As DirectoryInfo, MaxDepth As Integer) As Date
        Dim Time As Date = FolderInfo.LastWriteTimeUtc
        If MaxDepth > 0 Then
            For Each Folder In FolderInfo.EnumerateDirectories
                Dim FolderTime As Date = GetActualLastWriteTimeUtc(Folder, MaxDepth - 1)
                If FolderTime > Time Then Time = FolderTime
            Next
        End If
        Return Time
    End Function

End Module

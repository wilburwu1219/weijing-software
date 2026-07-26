using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KnxDebugger.Models;

namespace KnxDebugger.Services
{
    /// <summary>执行模式</summary>
    public enum ExecutionMode
    {
        Forward,     // 正循环 1→N
        Reverse,     // 反循环 N→1
        Random,      // 随机
        Timed        // 定时触发
    }

    /// <summary>执行引擎状态</summary>
    public class EngineStatus
    {
        public bool IsRunning { get; set; }
        public ExecutionMode Mode { get; set; }
        public int CurrentIndex { get; set; }
        public int TotalSent { get; set; }
        public string NextExecutionTime { get; set; }
        public string Countdown { get; set; }
    }

    /// <summary>
    /// 指令执行引擎 — 支持正循环、反循环、随机、定时触发
    /// </summary>
    public class ExecutionEngine
    {
        private readonly KnxService _knx;
        private CancellationTokenSource _cts;
        private bool _running;

        /// <summary>执行状态变化事件</summary>
        public event Action<EngineStatus> StatusChanged;

        /// <summary>单条指令执行完成事件</summary>
        public event Action<CommandItem, bool> CommandExecuted;

        public EngineStatus Status { get; } = new EngineStatus();

        public ExecutionEngine(KnxService knx)
        {
            _knx = knx;
        }

        /// <summary>启动执行</summary>
        public void Start(ExecutionMode mode, List<CommandItem> commands, TimeSpan? scheduledTime = null, int globalIntervalOverride = 0)
        {
            if (_running) return;

            var enabledCommands = commands.Where(c => c.Enabled).ToList();
            if (enabledCommands.Count == 0) return;

            _running = true;
            _cts = new CancellationTokenSource();
            Status.IsRunning = true;
            Status.Mode = mode;
            Status.TotalSent = 0;
            Status.CurrentIndex = 0;

            _ = Task.Run(() => RunLoop(mode, enabledCommands, scheduledTime, globalIntervalOverride, _cts.Token));
        }

        /// <summary>停止执行</summary>
        public void Stop()
        {
            _running = false;
            _cts?.Cancel();
            Status.IsRunning = false;
            StatusChanged?.Invoke(Status);
        }

        private async Task RunLoop(ExecutionMode mode, List<CommandItem> commands, TimeSpan? scheduledTime, int globalInterval, CancellationToken ct)
        {
            StatusChanged?.Invoke(Status);

            // 定时模式：等待到指定时间再执行一轮
            if (mode == ExecutionMode.Timed && scheduledTime.HasValue)
            {
                await RunTimedMode(commands, scheduledTime.Value, globalInterval, ct);
                return;
            }

            int index = 0;
            var rng = new Random();

            while (_running && !ct.IsCancellationRequested)
            {
                CommandItem cmd;

                switch (mode)
                {
                    case ExecutionMode.Forward:
                        cmd = commands[index % commands.Count];
                        index++;
                        break;

                    case ExecutionMode.Reverse:
                        cmd = commands[commands.Count - 1 - (index % commands.Count)];
                        index++;
                        break;

                    case ExecutionMode.Random:
                        cmd = commands[rng.Next(commands.Count)];
                        break;

                    default:
                        cmd = commands[index % commands.Count];
                        index++;
                        break;
                }

                Status.CurrentIndex = cmd.Index;
                StatusChanged?.Invoke(Status);

                bool success = await ExecuteCommand(cmd, _knx);
                Status.TotalSent++;
                CommandExecuted?.Invoke(cmd, success);
                StatusChanged?.Invoke(Status);

                // 等待间隔
                int interval = globalInterval > 0 ? globalInterval : cmd.Interval;
                try
                {
                    await Task.Delay(interval, ct);
                }
                catch (TaskCanceledException)
                {
                    break;
                }
            }

            Status.IsRunning = false;
            StatusChanged?.Invoke(Status);
        }

        private async Task RunTimedMode(List<CommandItem> commands, TimeSpan scheduledTime, int globalInterval, CancellationToken ct)
        {
            while (_running && !ct.IsCancellationRequested)
            {
                // 计算下一次执行时间
                var now = DateTime.Now;
                var nextRun = now.Date.Add(scheduledTime);
                if (nextRun <= now)
                    nextRun = nextRun.AddDays(1);

                Status.NextExecutionTime = nextRun.ToString("HH:mm:ss");

                // 倒计时循环
                while (_running && !ct.IsCancellationRequested && DateTime.Now < nextRun)
                {
                    var remaining = nextRun - DateTime.Now;
                    Status.Countdown = $"{remaining.Hours:D2}:{remaining.Minutes:D2}:{remaining.Seconds:D2}";
                    StatusChanged?.Invoke(Status);
                    try { await Task.Delay(1000, ct); }
                    catch (TaskCanceledException) { return; }
                }

                if (!_running || ct.IsCancellationRequested) break;

                // 执行一轮
                Status.Countdown = Loc.Get("Engine.Executing");
                StatusChanged?.Invoke(Status);

                foreach (var cmd in commands)
                {
                    if (!_running || ct.IsCancellationRequested) break;

                    Status.CurrentIndex = cmd.Index;
                    bool success = await ExecuteCommand(cmd, _knx);
                    Status.TotalSent++;
                    CommandExecuted?.Invoke(cmd, success);
                    StatusChanged?.Invoke(Status);

                    int interval = globalInterval > 0 ? globalInterval : cmd.Interval;
                    try { await Task.Delay(interval, ct); }
                    catch (TaskCanceledException) { break; }
                }

                Status.Countdown = Loc.Get("Engine.WaitingNextRound");
                StatusChanged?.Invoke(Status);
            }

            Status.IsRunning = false;
            StatusChanged?.Invoke(Status);
        }

        /// <summary>执行单条指令</summary>
        public static async Task<bool> ExecuteCommand(CommandItem cmd, KnxService knx)
        {
            if (!knx.IsConnected) return false;

            try
            {
                switch (cmd.MessageType)
                {
                    case "Write":
                        return await knx.WriteGroupValue(cmd.GroupAddress, cmd.Value, cmd.DptType, cmd.Priority);

                    case "Read":
                        return await knx.RequestGroupValue(cmd.GroupAddress, cmd.Priority);

                    case "Response":
                        return await knx.RespondGroupValue(cmd.GroupAddress, cmd.Value, cmd.DptType, cmd.Priority);

                    default:
                        return await knx.WriteGroupValue(cmd.GroupAddress, cmd.Value, cmd.DptType, cmd.Priority);
                }
            }
            catch
            {
                return false;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WeijingControl.Core.Knx;
using Xunit;

namespace WeijingControl.Core.Tests
{
    /// <summary>
    /// TelegramDeduplicator 单元测试 — 覆盖接收端精确去重的核心场景。
    /// 全部为纯逻辑测试，不依赖 Knx.Falcon SDK。
    /// </summary>
    public class TelegramDeduplicatorTests
    {
        // 默认 150ms 窗口
        private static readonly TimeSpan DefaultWindow = TimeSpan.FromMilliseconds(150);

        // 复现用户总线日志取证中的同一条报文字段
        private const string Source = "1.1.251";
        private const string Destination = "1/3/1";
        private const string EventType = "ValueWrite";
        private const string RawHex = "00";
        private const string Priority = "Low";
        private const int HopCount = 5;

        /// <summary>
        /// 场景①：4 条逐字节相同且间隔 &lt; 窗口的报文，仅第 1 条被接受（TryAccept 返回 false 仅 1 次）。
        /// 同时复现用户导出日志中 35ms 内 4 次重传被压制为 1 次的验收目标。
        /// </summary>
        [Fact]
        public void TryAccept_FourIdenticalWithinWindow_OnlyFirstAccepted()
        {
            // Arrange
            var dedupe = new TelegramDeduplicator(DefaultWindow);

            // Act — 4 条相同报文连续到达（间隔为 0，远小于 150ms 窗口）
            bool first = dedupe.TryAccept(Source, Destination, EventType, RawHex, Priority, HopCount);
            bool second = dedupe.TryAccept(Source, Destination, EventType, RawHex, Priority, HopCount);
            bool third = dedupe.TryAccept(Source, Destination, EventType, RawHex, Priority, HopCount);
            bool fourth = dedupe.TryAccept(Source, Destination, EventType, RawHex, Priority, HopCount);

            // Assert
            Assert.False(first, "第 1 条应为新报文，被接受（返回 false）。");
            Assert.True(second, "第 2 条为窗内重复，应被丢弃（返回 true）。");
            Assert.True(third, "第 3 条为窗内重复，应被丢弃（返回 true）。");
            Assert.True(fourth, "第 4 条为窗内重复，应被丢弃（返回 true）。");
        }

        /// <summary>
        /// 场景②：2 条相同但间隔 &gt; 窗口的报文，两条都被接受（窗口之外不应误杀）。
        /// </summary>
        [Fact]
        public void TryAccept_TwoIdenticalBeyondWindow_BothAccepted()
        {
            // Arrange
            var dedupe = new TelegramDeduplicator(DefaultWindow);

            // Act
            bool first = dedupe.TryAccept(Source, Destination, EventType, RawHex, Priority, HopCount);

            // 等待窗口过期（> 150ms）
            System.Threading.Thread.Sleep(200);

            bool second = dedupe.TryAccept(Source, Destination, EventType, RawHex, Priority, HopCount);

            // Assert
            Assert.False(first, "第 1 条应为新报文，被接受（返回 false）。");
            Assert.False(second, "超过窗口后，相同报文应被重新接受（返回 false）。");
        }

        /// <summary>
        /// 场景③：2 条任一字段不同的报文，两条都被接受（不应误杀正常差异报文）。
        /// 覆盖 6 个字段各自的差异性。
        /// </summary>
        [Theory]
        [InlineData("1.1.252", Destination, EventType, RawHex, Priority, HopCount)] // 源地址不同
        [InlineData(Source, "1/3/2", EventType, RawHex, Priority, HopCount)]        // 目标地址不同
        [InlineData(Source, Destination, "GroupRead", RawHex, Priority, HopCount)]  // 事件类型不同
        [InlineData(Source, Destination, EventType, "01", Priority, HopCount)]      // 原始字节不同
        [InlineData(Source, Destination, EventType, RawHex, "High", HopCount)]      // 优先级不同
        [InlineData(Source, Destination, EventType, RawHex, Priority, 6)]           // 跳数不同
        public void TryAccept_TwoDifferentFields_BothAccepted(
            string src, string dst, string evt, string raw, string prio, int hops)
        {
            // Arrange
            var dedupe = new TelegramDeduplicator(DefaultWindow);

            // Act
            bool first = dedupe.TryAccept(Source, Destination, EventType, RawHex, Priority, HopCount);
            bool second = dedupe.TryAccept(src, dst, evt, raw, prio, hops);

            // Assert
            Assert.False(first, "第 1 条应为新报文，被接受（返回 false）。");
            Assert.False(second, "字段不同的第 2 条应为新报文，被接受（返回 false）。");
        }

        /// <summary>
        /// 场景④：并发调用（Parallel.For 多线程）不抛异常，且结果稳定——
        /// 由于内部全操作（检测+记录）在单一 lock 内原子完成，窗内大量并发的相同报文
        /// 仅恰好 1 条被接受，其余均判定为重复。
        /// </summary>
        [Fact]
        public void TryAccept_ConcurrentIdenticalCalls_NoExceptionAndExactlyOneAccepted()
        {
            // Arrange
            // 使用较小窗口 + 轻量循环，确保整段并行在窗口内完成，从而得到确定性结果。
            var dedupe = new TelegramDeduplicator(TimeSpan.FromMilliseconds(100));
            const int iterations = 64;

            bool[] results = new bool[iterations];
            Exception captured = null;

            // Act — 64 条完全相同的报文并发到达
            try
            {
                Parallel.For(0, iterations, i =>
                {
                    results[i] = dedupe.TryAccept(Source, Destination, EventType, RawHex, Priority, HopCount);
                });
            }
            catch (Exception ex)
            {
                captured = ex;
            }

            // Assert
            Assert.Null(captured);

            int accepted = 0;
            foreach (bool r in results)
            {
                if (!r)
                {
                    accepted++;
                }
            }

            // 64 条完全相同的并发报文，因内部加锁保证原子性，窗口内仅恰好 1 条被接受。
            Assert.Equal(1, accepted);
        }

        /// <summary>
        /// 附加：空引用字段不抛异常，且按等价的空值处理（鲁棒性）。
        /// </summary>
        [Fact]
        public void TryAccept_NullFields_TreatedAsEmptyAndDoesNotThrow()
        {
            // Arrange
            var dedupe = new TelegramDeduplicator(DefaultWindow);

            // Act
            bool first = dedupe.TryAccept(null, null, null, null, null, 0);
            bool second = dedupe.TryAccept(null, null, null, null, null, 0);

            // Assert
            Assert.False(first);
            Assert.True(second, "两条相同（含 null 字段）应被判定为重复。");
        }
    }
}

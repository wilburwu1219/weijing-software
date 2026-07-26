using System;
using System.Collections.Generic;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 总线报文精确去重器。
    /// <para>
    /// 用于总线监测场景：同一物理帧被外部设备重传 / 接口回声导致在极短时间内被多次呈现。
    /// 在接收入口基于报文的"指纹"（源地址 / 目标地址 / 事件类型 / 原始字节 / 优先级 / 跳数）
    /// 做时间窗去重，窗内完全相同的报文只放行一次，避免 UI 重复呈现与计数虚高。
    /// </para>
    /// <para>
    /// 本类为纯逻辑类，<b>不依赖 Knx.Falcon</b>，便于单元测试与独立复用。
    /// 内部以 <see cref="lock"/> 保证线程安全，因为 Falcon SDK 的回调可能并发触发。
    /// </para>
    /// </summary>
    /// <remarks>
    /// 方法语义约定（注意与常见命名相反）：
    /// <list type="bullet">
    ///   <item><description><c>TryAccept</c> 返回 <c>true</c> 表示"该报文是窗内重复、应被丢弃"。</description></item>
    ///   <item><description><c>TryAccept</c> 返回 <c>false</c> 表示"报文是新的、应被接受处理"。</description></item>
    /// </list>
    /// </remarks>
    public sealed class TelegramDeduplicator
    {
        /// <summary>字段拼接分隔符（NUL），避免不同字段拼接后产生歧义，且不会出现在地址/字节字段中。</summary>
        private const char FieldSeparator = '\u0000';

        /// <summary>去重时间窗：两条逐字节相同的报文若间隔小于该值，后到的被判定为重复。</summary>
        private readonly TimeSpan _window;

        /// <summary>近期记录容量上限，超过则淘汰最旧条目，控制内存与扫描开销。</summary>
        private readonly int _capacity;

        /// <summary>线程同步锁对象。</summary>
        private readonly object _syncRoot = new object();

        /// <summary>近期报文指纹记录，按时间顺序（尾插头删）维护，便于过期淘汰。</summary>
        private readonly LinkedList<Entry> _recent = new LinkedList<Entry>();

        /// <summary>
        /// 初始化去重器。
        /// </summary>
        /// <param name="window">去重时间窗。两条相同报文的间隔小于该值时，后到的被丢弃。</param>
        /// <param name="capacity">近期记录容量上限（默认 32）。插入时淘汰超过窗口的旧条目，超出容量再淘汰最旧条目。</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="window"/> 非正或 <paramref name="capacity"/> 小于 1。</exception>
        public TelegramDeduplicator(TimeSpan window, int capacity = 32)
        {
            if (window <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(window), "去重窗口必须为正数。");
            }

            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "容量必须不小于 1。");
            }

            _window = window;
            _capacity = capacity;
        }

        /// <summary>去重时间窗（只读）。</summary>
        public TimeSpan Window => _window;

        /// <summary>近期记录容量上限（只读）。</summary>
        public int Capacity => _capacity;

        /// <summary>
        /// 尝试接收一条报文，判断其是否为窗内重复。
        /// </summary>
        /// <param name="source">源地址（如 "1.1.251"）。</param>
        /// <param name="destination">目标组地址（如 "1/3/1"）。</param>
        /// <param name="eventType">事件类型（如 "ValueWrite"）。</param>
        /// <param name="rawHex">原始字节的十六进制串（如 "00"）。</param>
        /// <param name="priority">报文优先级（如 "Low"）。</param>
        /// <param name="hopCount">跳数。</param>
        /// <returns>
        /// <c>true</c> 表示该报文在去重窗口内已出现过（是重复，调用方应丢弃）；
        /// <c>false</c> 表示该报文是新的（调用方应接受并处理）。
        /// </returns>
        public bool TryAccept(
            string source,
            string destination,
            string eventType,
            string rawHex,
            string priority,
            int hopCount)
        {
            string signature = BuildSignature(source, destination, eventType, rawHex, priority, hopCount);

            lock (_syncRoot)
            {
                DateTime now = DateTime.UtcNow;
                bool isDuplicate = false;

                // 单次遍历：淘汰超过窗口的旧记录，同时检测窗内是否存在相同指纹。
                LinkedListNode<Entry> node = _recent.First;
                while (node != null)
                {
                    LinkedListNode<Entry> next = node.Next;
                    Entry entry = node.Value;

                    if (now - entry.TimestampUtc > _window)
                    {
                        // 已过期，淘汰以控制内存与扫描开销。
                        _recent.Remove(node);
                    }
                    else if (entry.Signature == signature)
                    {
                        // 窗口内存在相同指纹，判定为重复。
                        isDuplicate = true;
                    }

                    node = next;
                }

                if (isDuplicate)
                {
                    // 重复报文：不更新时间戳、不重新记录。
                    return true;
                }

                // 新报文：记录并维持容量上限。
                _recent.AddLast(new Entry(signature, now));
                while (_recent.Count > _capacity)
                {
                    _recent.RemoveFirst();
                }

                return false;
            }
        }

        /// <summary>
        /// 清空所有近期记录。连接重建等场景下可调用以立即放行后续报文。
        /// </summary>
        public void Clear()
        {
            lock (_syncRoot)
            {
                _recent.Clear();
            }
        }

        /// <summary>
        /// 基于 6 个字段按固定顺序拼接出稳定指纹。
        /// 使用 NUL 分隔避免拼接歧义；采用完整字符串而非哈希，杜绝哈希碰撞导致的误杀。
        /// </summary>
        private static string BuildSignature(
            string source,
            string destination,
            string eventType,
            string rawHex,
            string priority,
            int hopCount)
        {
            return string.Concat(
                (source ?? string.Empty), FieldSeparator,
                (destination ?? string.Empty), FieldSeparator,
                (eventType ?? string.Empty), FieldSeparator,
                (rawHex ?? string.Empty), FieldSeparator,
                (priority ?? string.Empty), FieldSeparator,
                hopCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>单条近期报文记录。</summary>
        private sealed class Entry
        {
            /// <summary>报文指纹。</summary>
            public string Signature { get; }

            /// <summary>记录时间戳（UTC）。</summary>
            public DateTime TimestampUtc { get; }

            /// <summary>构造记录。</summary>
            /// <param name="signature">报文指纹。</param>
            /// <param name="timestampUtc">记录时间戳（UTC）。</param>
            public Entry(string signature, DateTime timestampUtc)
            {
                Signature = signature;
                TimestampUtc = timestampUtc;
            }
        }
    }
}

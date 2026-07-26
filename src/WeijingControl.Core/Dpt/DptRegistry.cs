using System;
using System.Collections.Generic;
using System.Linq;
using WeijingControl.Core.Dpt.Handlers;

namespace WeijingControl.Core.Dpt
{
    /// <summary>
    /// DPT 类型注册表 — 注册和管理所有 DPT handler 工厂。
    /// 构造函数中注册全部 15 种 DPT 类型。
    /// 支持运行时动态注册新的 DPT handler。
    /// </summary>
    public class DptRegistry
    {
        private readonly Dictionary<string, Func<IDptHandler>> _factories = new Dictionary<string, Func<IDptHandler>>();
        private readonly List<IDptHandler> _handlerInstances = new List<IDptHandler>();

        /// <summary>
        /// 构造函数 — 注册全部 15 种 DPT handler。
        /// </summary>
        public DptRegistry()
        {
            Register("1.001", () => new Dpt1SwitchHandler());
            Register("1.002", () => new Dpt1BoolHandler());
            Register("3.008", () => new Dpt2StepHandler());
            Register("5.001", () => new Dpt5PercentageHandler());
            Register("5.010", () => new Dpt5ScalingHandler());
            Register("6.001", () => new Dpt6UnsignedHandler());
            Register("9.001", () => new Dpt9FloatHandler());
            Register("10.001", () => new Dpt10TimeHandler());
            Register("11.001", () => new Dpt11DateHandler());
            Register("12.001", () => new Dpt12UnsignedHandler());
            Register("16.001", () => new Dpt16StringHandler());
            Register("17.001", () => new Dpt17SceneHandler());
            Register("20.102", () => new Dpt20HvacHandler());
            Register("232.600", () => new Dpt232RgbHandler());
            Register("242.600", () => new Dpt242RgbcwHandler());

            // 注意：Register() 方法内部已将 handler 实例添加到 _handlerInstances，
            // 此处无需再循环创建。避免重复注册。
        }

        /// <summary>
        /// 注册 DPT handler 工厂。
        /// </summary>
        /// <param name="dptType">DPT 类型标识（如 "1.001"）</param>
        /// <param name="factory">handler 创建工厂</param>
        public void Register(string dptType, Func<IDptHandler> factory)
        {
            _factories[dptType] = factory;
            _handlerInstances.Add(factory());
        }

        /// <summary>
        /// 根据输入的 DPT 类型字符串查找匹配的 handler 实例。
        /// 遍历所有已注册 handler，调用 CanHandle 进行模糊匹配。
        /// </summary>
        /// <param name="dptType">DPT 类型字符串（支持 "DPT 9.001 (Temperature)" 格式）</param>
        /// <returns>匹配的 handler 实例；未找到返回 null</returns>
        public IDptHandler? FindHandler(string dptType)
        {
            return _handlerInstances.FirstOrDefault(h => h.CanHandle(dptType));
        }

        /// <summary>
        /// 获取所有已注册 handler 的缓存实例。
        /// </summary>
        internal IReadOnlyList<IDptHandler> GetAllHandlers() => _handlerInstances.AsReadOnly();

        /// <summary>
        /// 获取所有已注册的 DPT 类型标识列表。
        /// </summary>
        /// <returns>DPT 类型字符串的只读列表</returns>
        public IReadOnlyList<string> GetAllRegisteredTypes()
        {
            return _factories.Keys.ToList().AsReadOnly();
        }
    }
}

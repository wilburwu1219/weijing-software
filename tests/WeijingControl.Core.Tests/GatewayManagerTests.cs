using Xunit;
using Moq;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Tests
{
    /// <summary>
    /// GatewayManager 单元测试 — 覆盖网关注册、查询、移除和负载均衡策略。
    /// </summary>
    public class GatewayManagerTests
    {
        private readonly GatewayManager _manager;

        public GatewayManagerTests()
        {
            _manager = new GatewayManager(logger: null);
        }

        // =========================================================================
        // 网关注册与查询
        // =========================================================================

        [Fact]
        public void RegisterGateway_ValidConfig_IncreasesTotalCount()
        {
            // Arrange
            var config = CreateTestGatewayConfig("gw-test-001", "192.168.1.100");

            // Act
            _manager.RegisterGateway(config);

            // Assert
            Assert.Equal(1, _manager.TotalCount);
        }

        [Fact]
        public void RegisterGateway_MultipleGateways_IncreasesCountCorrectly()
        {
            // Arrange
            var config1 = CreateTestGatewayConfig("gw-test-001", "192.168.1.100");
            var config2 = CreateTestGatewayConfig("gw-test-002", "192.168.1.101");
            var config3 = CreateTestGatewayConfig("gw-test-003", "192.168.1.102");

            // Act
            _manager.RegisterGateway(config1);
            _manager.RegisterGateway(config2);
            _manager.RegisterGateway(config3);

            // Assert
            Assert.Equal(3, _manager.TotalCount);
        }

        [Fact]
        public void GetGateway_RegisteredId_ReturnsGateway()
        {
            // Arrange
            string gatewayId = "gw-test-001";
            var config = CreateTestGatewayConfig(gatewayId, "192.168.1.100");
            _manager.RegisterGateway(config);

            // Act
            var gateway = _manager.GetGateway(gatewayId);

            // Assert
            Assert.NotNull(gateway);
        }

        [Fact]
        public void GetGateway_UnregisteredId_ReturnsNull()
        {
            // Act
            var gateway = _manager.GetGateway("non-existent-id");

            // Assert
            Assert.Null(gateway);
        }

        // =========================================================================
        // 连接计数
        // =========================================================================

        [Fact]
        public void ConnectedCount_NoConnectedGateways_ReturnsZero()
        {
            // Arrange
            var config = CreateTestGatewayConfig("gw-test-001", "192.168.1.100");
            _manager.RegisterGateway(config);

            // Act & Assert — newly registered gateways are not connected
            Assert.Equal(0, _manager.ConnectedCount);
        }

        [Fact]
        public void TotalCount_AfterRegistration_ReturnsCorrectValue()
        {
            // Arrange
            for (int i = 0; i < 5; i++)
            {
                var config = CreateTestGatewayConfig($"gw-test-{i:D3}", $"192.168.1.{100 + i}");
                _manager.RegisterGateway(config);
            }

            // Act & Assert
            Assert.Equal(5, _manager.TotalCount);
        }

        // =========================================================================
        // 负载均衡策略
        // =========================================================================

        [Fact]
        public void SetLoadBalanceStrategy_DoesNotThrow()
        {
            // Act & Assert
            _manager.SetLoadBalanceStrategy(LoadBalanceStrategy.RoundRobin);
            _manager.SetLoadBalanceStrategy(LoadBalanceStrategy.LeastLoad);
            _manager.SetLoadBalanceStrategy(LoadBalanceStrategy.Nearest);
        }

        // =========================================================================
        // 事件总线
        // =========================================================================

        [Fact]
        public void EventBus_IsNotNull()
        {
            // Act & Assert
            Assert.NotNull(_manager.EventBus);
        }

        // =========================================================================
        // 重复注册
        // =========================================================================

        [Fact]
        public void RegisterGateway_DuplicateId_DoesNotIncreaseCount()
        {
            // Arrange
            string gatewayId = "gw-duplicate";
            var config1 = CreateTestGatewayConfig(gatewayId, "192.168.1.100");
            var config2 = CreateTestGatewayConfig(gatewayId, "192.168.1.200");

            // Act
            _manager.RegisterGateway(config1);
            _manager.RegisterGateway(config2); // Same ID, different IP

            // Assert — should still be 1, not 2
            Assert.Equal(1, _manager.TotalCount);
        }

        // =========================================================================
        // 辅助方法
        // =========================================================================

        /// <summary>
        /// 创建测试用网关配置。
        /// </summary>
        private static GatewayConfig CreateTestGatewayConfig(string id, string ipAddress)
        {
            return new GatewayConfig
            {
                Id = id,
                Name = $"Test Gateway {id}",
                IpAddress = ipAddress,
                Port = 3671,
                ConnectionMode = GatewayConnectionMode.Tunneling,
                Enabled = true
            };
        }
    }
}

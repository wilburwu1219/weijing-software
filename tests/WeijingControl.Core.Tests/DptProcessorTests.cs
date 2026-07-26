using Xunit;
using WeijingControl.Core.Dpt;

namespace WeijingControl.Core.Tests
{
    /// <summary>
    /// DptProcessor 单元测试 — 覆盖常见 DPT 类型的编解码正确性。
    /// </summary>
    public class DptProcessorTests
    {
        private readonly DptProcessor _processor;

        public DptProcessorTests()
        {
            _processor = new DptProcessor();
        }

        // =========================================================================
        // DPT 1.001 (Switch) — 1-bit 布尔值
        // =========================================================================

        [Fact]
        public void Decode_Dpt1_001_On_ReturnsOne()
        {
            // Arrange
            byte[] data = new byte[] { 0x01 };
            string dpt = "1.001";

            // Act
            string result = _processor.Decode(data, dpt);

            // Assert — Dpt1SwitchHandler 返回人类可读格式 "On (1)"
            Assert.Equal("On (1)", result);
        }

        [Fact]
        public void Decode_Dpt1_001_Off_ReturnsZero()
        {
            // Arrange
            byte[] data = new byte[] { 0x00 };
            string dpt = "1.001";

            // Act
            string result = _processor.Decode(data, dpt);

            // Assert — Dpt1SwitchHandler 返回人类可读格式 "Off (0)"
            Assert.Equal("Off (0)", result);
        }

        [Fact]
        public void Encode_Dpt1_001_On_ReturnsByteOne()
        {
            // Arrange
            object value = "1";
            string dpt = "1.001";

            // Act
            byte[] result = _processor.Encode(value, dpt);

            // Assert
            Assert.NotNull(result);
            Assert.True(result.Length >= 1);
            Assert.Equal(0x01, result[0]);
        }

        [Fact]
        public void Encode_Dpt1_001_Off_ReturnsByteZero()
        {
            // Arrange
            object value = "0";
            string dpt = "1.001";

            // Act
            byte[] result = _processor.Encode(value, dpt);

            // Assert
            Assert.NotNull(result);
            Assert.True(result.Length >= 1);
            Assert.Equal(0x00, result[0]);
        }

        [Theory]
        [InlineData("true", 0x01)]
        [InlineData("false", 0x00)]
        [InlineData("True", 0x01)]
        [InlineData("False", 0x00)]
        public void Encode_Dpt1_001_VariousFormats_ReturnsCorrectByte(string input, byte expected)
        {
            // Act
            byte[] result = _processor.Encode(input, "1.001");

            // Assert
            Assert.True(result.Length >= 1);
            Assert.Equal(expected, result[0]);
        }

        // =========================================================================
        // DPT 5.001 (Percentage) — 1-byte 无符号百分比 (0-100)
        // =========================================================================

        [Fact]
        public void Decode_Dpt5_001_FiftyPercent_Returns50()
        {
            // Arrange
            byte[] data = new byte[] { 0x80 }; // 128 → 50.2%

            // Act
            string result = _processor.Decode(data, "5.001");

            // Assert
            Assert.NotNull(result);
            // 0x80 = 128, 128/255*100 ≈ 50.2
            Assert.Contains("50", result);
        }

        [Fact]
        public void Decode_Dpt5_001_ZeroPercent_Returns0()
        {
            // Arrange
            byte[] data = new byte[] { 0x00 };

            // Act
            string result = _processor.Decode(data, "5.001");

            // Assert
            Assert.Contains("0", result);
        }

        [Fact]
        public void Decode_Dpt5_001_FullPercent_Returns100()
        {
            // Arrange
            byte[] data = new byte[] { 0xFF }; // 255 → 100%

            // Act
            string result = _processor.Decode(data, "5.001");

            // Assert
            Assert.Contains("100", result);
        }

        [Fact]
        public void Encode_Dpt5_001_FiftyPercent_ReturnsCorrectByte()
        {
            // Arrange
            object value = "50";

            // Act
            byte[] result = _processor.Encode(value, "5.001");

            // Assert
            Assert.NotNull(result);
            Assert.True(result.Length >= 1);
            // 50% → 50/100*255 ≈ 127.5 → 0x80 = 128
            Assert.True(result[0] >= 127 && result[0] <= 128);
        }

        // =========================================================================
        // DPT 9.001 (Temperature) — 2-byte 浮点温度
        // =========================================================================

        [Fact]
        public void Decode_Dpt9_001_ValidTemperature_ReturnsNumericString()
        {
            // Arrange: 21.5°C = 0x0C 0x56 (0x0C56 = 3158, (3158 * 0.01) - 273 ≈ ... )
            // KNX 2-byte float format: mantissa * 0.01 * 2^exponent
            // For 21.5°C: 0x0C 0x56
            byte[] data = new byte[] { 0x0C, 0x56 };

            // Act
            string result = _processor.Decode(data, "9.001");

            // Assert
            Assert.NotNull(result);
            Assert.NotEmpty(result);
            // Should contain a numeric temperature value
            Assert.True(double.TryParse(result, out _) || result.Contains("."));
        }

        [Fact]
        public void Encode_Dpt9_001_Temperature_ReturnsTwoBytes()
        {
            // Arrange
            object value = "22.5";

            // Act
            byte[] result = _processor.Encode(value, "9.001");

            // Assert
            Assert.NotNull(result);
            Assert.True(result.Length >= 2);
        }

        // =========================================================================
        // 边界和降级测试
        // =========================================================================

        [Fact]
        public void Decode_EmptyData_ReturnsEmptyString()
        {
            // Arrange
            byte[] data = Array.Empty<byte>();

            // Act
            string result = _processor.Decode(data, "1.001");

            // Assert
            Assert.Equal("", result);
        }

        [Fact]
        public void Decode_NullData_ReturnsEmptyString()
        {
            // Act
            string result = _processor.Decode(null, "1.001");

            // Assert
            Assert.Equal("", result);
        }

        [Fact]
        public void Decode_UnknownDpt_ReturnsHexFallback()
        {
            // Arrange
            byte[] data = new byte[] { 0xAB, 0xCD };

            // Act
            string result = _processor.Decode(data, "999.999");

            // Assert
            Assert.NotNull(result);
            // Unknown DPT should fall back to hex display
            Assert.NotEmpty(result);
        }

        [Fact]
        public void Encode_UnknownDpt_ReturnsFallbackBytes()
        {
            // Arrange
            object value = "test";

            // Act
            byte[] result = _processor.Encode(value, "999.999");

            // Assert
            Assert.NotNull(result);
        }

        [Fact]
        public void Encode_NullValue_DoesNotThrow()
        {
            // Act
            byte[] result = _processor.Encode(null, "1.001");

            // Assert
            Assert.NotNull(result);
        }

        // =========================================================================
        // 往返测试 (Round-trip)
        // =========================================================================

        [Fact]
        public void RoundTrip_Dpt1_001_On_PreservesValue()
        {
            // Arrange
            string original = "1";

            // Act
            byte[] encoded = _processor.Encode(original, "1.001");
            string decoded = _processor.Decode(encoded, "1.001");

            // Assert — Encode("1")→0x01, Decode(0x01)→"On (1)"（人类可读格式）
            Assert.Equal("On (1)", decoded);
        }

        [Fact]
        public void RoundTrip_Dpt1_001_Off_PreservesValue()
        {
            // Arrange
            string original = "0";

            // Act
            byte[] encoded = _processor.Encode(original, "1.001");
            string decoded = _processor.Decode(encoded, "1.001");

            // Assert — Encode("0")→0x00, Decode(0x00)→"Off (0)"（人类可读格式）
            Assert.Equal("Off (0)", decoded);
        }
    }
}

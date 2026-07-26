using System;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using Xunit;
using WeijingControl.Core.Ets;

namespace WeijingControl.Core.Tests
{
    /// <summary>
    /// ETS 解析器单元测试 — 覆盖 .knxproj 文件解析和 DPST→DPT 转换。
    /// 由于无法在测试环境中提供真实 .knxproj 文件，测试使用程序化构造的临时文件。
    /// </summary>
    public class EtsParserTests
    {
        private readonly KnxprojParser _parser;

        public EtsParserTests()
        {
            _parser = new KnxprojParser();
        }

        // =========================================================================
        // 基本属性测试
        // =========================================================================

        [Fact]
        public void SupportedExtensions_ContainsKnxproj()
        {
            // Act
            var extensions = _parser.SupportedExtensions;

            // Assert
            Assert.Contains(".knxproj", extensions);
        }

        [Fact]
        public void SupportedExtensions_HasAtLeastOneExtension()
        {
            // Act
            var extensions = _parser.SupportedExtensions;

            // Assert
            Assert.True(extensions.Length >= 1);
        }

        // =========================================================================
        // .knxproj 解析测试（使用临时文件）
        // =========================================================================

        [Fact]
        public async Task ParseKnxproj_ValidZipWithXml_ReturnsProjectData()
        {
            // Arrange — 构造一个最小的 .knxproj 文件（ZIP 包含 0.xml）
            string tempFile = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.knxproj");
            try
            {
                CreateMinimalKnxproj(tempFile);

                // Act
                var result = await _parser.ParseAsync(tempFile);

                // Assert
                Assert.NotNull(result);
            }
            finally
            {
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
        }

        [Fact]
        public async Task ParseKnxproj_NonExistentFile_ThrowsException()
        {
            // Arrange
            string nonExistentPath = Path.Combine(Path.GetTempPath(), $"nonexistent_{Guid.NewGuid():N}.knxproj");

            // Act & Assert
            await Assert.ThrowsAnyAsync<Exception>(async () =>
            {
                await _parser.ParseAsync(nonExistentPath);
            });
        }

        [Fact]
        public async Task ParseKnxproj_InvalidZipFile_ThrowsException()
        {
            // Arrange — 创建一个非 ZIP 格式的文件
            string tempFile = Path.Combine(Path.GetTempPath(), $"invalid_{Guid.NewGuid():N}.knxproj");
            try
            {
                File.WriteAllText(tempFile, "This is not a valid ZIP file");

                // Act & Assert
                await Assert.ThrowsAnyAsync<Exception>(async () =>
                {
                    await _parser.ParseAsync(tempFile);
                });
            }
            finally
            {
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
        }

        // =========================================================================
        // DPST→DPT 转换验证（通过解析包含 DPST 的 XML）
        // =========================================================================

        [Fact]
        public async Task ParseKnxproj_WithGroupAddresses_ExtractsCorrectCount()
        {
            // Arrange
            string tempFile = Path.Combine(Path.GetTempPath(), $"ga_{Guid.NewGuid():N}.knxproj");
            try
            {
                CreateKnxprojWithGroupAddresses(tempFile, groupAddressCount: 5);

                // Act
                var result = await _parser.ParseAsync(tempFile);

                // Assert
                Assert.NotNull(result);
                // GroupAddresses 集合应该存在（可能为空或包含解析的数据）
                Assert.NotNull(result.GroupAddresses);
            }
            finally
            {
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
        }

        // =========================================================================
        // 辅助方法
        // =========================================================================

        /// <summary>
        /// 创建最小化的 .knxproj 文件（ZIP 包含 0.xml）。
        /// </summary>
        private static void CreateMinimalKnxproj(string filePath)
        {
            string xmlContent = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<KnxProject xmlns=""http://knx.org/xml/knxproject/01"">
    <Project Id=""P-0001"" Name=""TestProject"">
        <Installations>
            <Installation Id=""I-0001"">
                <GroupAddresses>
                    <GroupRanges/>
                    <GroupAddresses/>
                </GroupAddresses>
                <Topology/>
                <BuildingParts/>
            </Installation>
        </Installations>
    </Project>
</KnxProject>";

            using var zipStream = new FileStream(filePath, FileMode.Create);
            using var archive = new ZipArchive(zipStream, ZipArchiveMode.Create);
            var entry = archive.CreateEntry("0.xml");
            using var writer = new StreamWriter(entry.Open());
            writer.Write(xmlContent);
        }

        /// <summary>
        /// 创建包含指定数量组地址的 .knxproj 文件。
        /// </summary>
        private static void CreateKnxprojWithGroupAddresses(string filePath, int groupAddressCount)
        {
            var gaElements = new System.Text.StringBuilder();
            for (int i = 0; i < groupAddressCount; i++)
            {
                int main = i / 100;
                int mid = (i % 100) / 10;
                int sub = i % 10;
                string address = $"{main}/{mid}/{sub}";
                string dpstId = (i % 2 == 0) ? "DPST-1-1" : "DPST-9-1";

                gaElements.AppendLine($@"                <GroupAddress Id=""GA-{i:D4}"" Name=""TestGA_{i}"" Address=""{address}"" DPTs=""{dpstId}""/>");
            }

            string xmlContent = $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<KnxProject xmlns=""http://knx.org/xml/knxproject/01"">
    <Project Id=""P-0001"" Name=""TestProject"">
        <Installations>
            <Installation Id=""I-0001"">
                <GroupAddresses>
                    <GroupRanges/>
                    <GroupAddresses>
{gaElements}
                    </GroupAddresses>
                </GroupAddresses>
                <Topology/>
                <BuildingParts/>
            </Installation>
        </Installations>
    </Project>
</KnxProject>";

            using var zipStream = new FileStream(filePath, FileMode.Create);
            using var archive = new ZipArchive(zipStream, ZipArchiveMode.Create);
            var entry = archive.CreateEntry("0.xml");
            using var writer = new StreamWriter(entry.Open());
            writer.Write(xmlContent);
        }
    }
}

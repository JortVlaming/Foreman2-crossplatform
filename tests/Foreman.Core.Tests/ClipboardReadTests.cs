using Foreman.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ForemanTest {
    [TestClass]
    public class ClipboardReadTests {
        [TestMethod]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow("some text the user copied")]
        public void NonJsonClipboard_IsTreatedAsNothingToPaste(string clipboard) {
            Assert.IsNull(GraphSaveReader.ReadNodeCopyOptions(clipboard));
            Assert.IsNull(GraphSaveReader.ReadKeyNodeClipboard(clipboard));
        }
    }
}

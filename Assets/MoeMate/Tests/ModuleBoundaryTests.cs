using System.Linq;
using NUnit.Framework;
namespace MoeMate.Tests {
    public class ModuleBoundaryTests {
        [Test]public void DesktopDoesNotReferenceConcreteAvatarModules(){
            var refs=typeof(Desktop.Companion).Assembly.GetReferencedAssemblies().Select(a=>a.Name).ToArray();
            CollectionAssert.DoesNotContain(refs,"MoeMate.Vrm");CollectionAssert.DoesNotContain(refs,"MoeMate.Flat");CollectionAssert.DoesNotContain(refs,"MoeMate.Model3");
            CollectionAssert.Contains(refs,"MoeMate.Motion");
        }
    }
}

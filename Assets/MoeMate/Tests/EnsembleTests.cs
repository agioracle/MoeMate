using System.Collections.Generic;
using NUnit.Framework;
namespace MoeMate.Tests
{
    public class EnsembleTests
    {
        [Test] public void LegacyDirectoryCannotShadowOriginalLibrary()
        {
            string support=System.IO.Path.Combine(System.IO.Path.GetTempPath(),System.Guid.NewGuid().ToString("N"));
            string stable=System.IO.Path.Combine(support,"org.moemate.desktop");
            string legacy=System.IO.Path.Combine(support,"MoeMate","MoeMate");
            try{
                System.IO.Directory.CreateDirectory(legacy);
                Assert.AreEqual(stable,Desktop.Companion.MacProfileRoot(support));
                System.IO.File.WriteAllText(System.IO.Path.Combine(legacy,"desktop.json"),"{}");
                Assert.AreEqual(legacy,Desktop.Companion.MacProfileRoot(support));
                System.IO.Directory.CreateDirectory(stable);
                System.IO.File.WriteAllText(System.IO.Path.Combine(stable,"desktop.json.bak"),"{}");
                Assert.AreEqual(stable,Desktop.Companion.MacProfileRoot(support));
            }finally{System.IO.Directory.Delete(support,true);}
        }
        [Test] public void IsolateNames()
        {
            Assert.True(EnsembleBudget.ValidName("pet_2"));
            foreach(var n in new[]{"../a","a/b","","X","a.b",new string('a',33)})Assert.False(EnsembleBudget.ValidName(n));
        }
        [Test] public void CapsPreserveLowerLimits()
        {
            Assert.AreEqual(60,EnsembleBudget.Limit(1,60,false));
            Assert.AreEqual(30,EnsembleBudget.Limit(3,60,false));
            Assert.AreEqual(24,EnsembleBudget.Limit(9,60,false));
            Assert.AreEqual(15,EnsembleBudget.Limit(9,60,true));
            Assert.AreEqual(5,EnsembleBudget.Limit(9,5,true));
        }
        [Test] public void DistinctGridCellsShareAClock()
        {
            foreach(int count in new[]{3,9})foreach(float aspect in new[]{.7f,1.6f}){
                var seen=new HashSet<(float,float)>();
                var frame=new AvatarFrame{Seconds=42};
                for(int i=0;i<count;i++){
                    EnsembleBudget.Place(ref frame,i,count,aspect);
                    Assert.True(seen.Add((frame.OffsetX,frame.OffsetY)));
                    Assert.Less(System.Math.Abs(frame.OffsetY),1);
                    Assert.Less(System.Math.Abs(frame.OffsetX),aspect);
                    Assert.AreEqual(42,frame.Seconds);
                }
            }
        }
    }
}

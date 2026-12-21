using System;
using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class WardrobeTests
    {
        [Test] public void SameGroupRestoresCoveredParts(){
            var look=new Look();
            string[] names={"coat","coat","body"};
            look.AddPiece("blue.glb");look.AddPiece("red.glb");look.AddPiece("scarf.glb");
            look.pieces[0].covers.Add(Look.PartKey(names,1));
            look.pieces[2].covers.Add(Look.PartKey(names,0));
            look.SetPiece(0,1,true);
            CollectionAssert.AreEquivalent(new[]{0,1},look.HiddenParts(names));
            look.SetPiece(1,1,true);
            CollectionAssert.AreEqual(new[]{0},look.HiddenParts(names));
            CollectionAssert.AreEqual(new[]{"red.glb","scarf.glb"},look.Clothing());
            look.SetPiece(0,1,true);
            CollectionAssert.AreEqual(new[]{"blue.glb","scarf.glb"},look.Clothing());
            Assert.Throws<ArgumentException>(()=>look.SetPiece(0,9,true));
            Assert.IsTrue(look.pieces[0].enabled);
        }
        [Test] public void OneItemPerBone()
        {
            var outfit=new Look();
            outfit.Place(new Mount{path="first.glb"});
            outfit.Place(new Mount{path="second.glb"});
            Assert.AreEqual(1,outfit.mounts.Count);
            Assert.AreEqual("second.glb",outfit.mounts[0].path);
            Assert.Throws<ArgumentException>(()=>outfit.Place(new Mount{path="broken.glb",size=0}));
            Assert.AreEqual(1,outfit.mounts.Count);
        }
        [Test] public void RecoveryIsScoped()
        {
            var data=new Wardrobe();
            data.slots[3]=new Look{body=30,legs=60,head=270};
            data.slots[4]=new Look{body=0};
            data.current.mounts.Add(null);
            data.Normalize();
            Assert.AreEqual(8,data.slots.Length);
            Assert.AreEqual(270,data.slots[3].head);
            Assert.IsNull(data.slots[4]);Assert.IsEmpty(data.current.mounts);
        }
        [Test] public void OldSettingsGetEmptyWardrobe()
        {
            var s=Settings.Parse("{\"version\":2}");
            Assert.IsEmpty(s.orbitPreferences.wardrobe.current.mounts);
        }
        [Test] public void RejectInvalidCatalogPaths()
        {
            var p=new PackEntry{id="demo.hat",entry="../x.glb",kind="accessory",bone="Head",sha256=new string('a',64)};
            Assert.Throws<System.IO.InvalidDataException>(()=>p.Resolve("/unused"));
            p.entry="x.glb";p.id="../bad";
            Assert.Throws<System.IO.InvalidDataException>(()=>p.Resolve("/unused"));
        }
    }
}

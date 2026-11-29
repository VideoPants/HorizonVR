using HorizonVR.Core;
using NUnit.Framework;
using UnityEngine;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>Fitted spots on a zone (sockets, slots, bays): exact ID first, then a free spot for the type.</summary>
    public class ZoneFitTests
    {
        [Test]
        public void IdMatchWins_ThenFirstFreeTypeSpot()
        {
            var root = new GameObject("Board");
            try
            {
                var zone = root.AddComponent<Zone>();
                Transform Spot(string n) { var t = new GameObject(n).transform; t.SetParent(root.transform); return t; }
                var socket = Spot("Socket");
                var a = Spot("RamSlot_A");
                var b = Spot("RamSlot_B");
                zone.SetFit("PU01_CPU", socket);
                zone.SetFit("ram", a);
                zone.SetFit("ram", b);
                Assert.AreEqual(3, zone.Fits.Count);

                Assert.IsTrue(zone.TryGetFit("PU01_CPU", "cpu", null, out var spot));
                Assert.AreSame(socket, spot);
                Assert.IsTrue(zone.TryGetFit("PR02_RAM_Stick", "ram", s => s != a, out spot));
                Assert.AreSame(b, spot, "slot A is taken");
                Assert.IsFalse(zone.TryGetFit("PG01_GPU", "gpu", null, out _));

                zone.SetFit("ram", a); // re-wiring replaces, not duplicates
                Assert.AreEqual(3, zone.Fits.Count);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}

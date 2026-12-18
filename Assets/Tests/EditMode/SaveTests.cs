using System;
using System.Diagnostics;
using System.IO;
using Lemons.Core;
using Lemons.Core.Save;
using Lemons.Core.Simulation;
using Lemons.Platform;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Lemons.Tests
{
    /// <summary>Criterio de M5 (§21): guardado con copias, migraciones, archivos rotos y progreso offline (§13).</summary>
    public class SaveTests
    {
        private string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "lemons-save-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        /// <summary>Partida a media altura: negocios, niveles, empleados, gerente, artículos y vehículos.</summary>
        private static GameSimulation MidGame()
        {
            var sim = TestData.NewSim(7);
            sim.State.Money = 1e9;
            sim.Execute(new UnlockBusinessCommand { BusinessId = "tacos" });
            for (int i = 0; i < 12; i++) sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 0 });
            sim.Execute(new HireCandidateCommand { BusinessId = "lemonade", Candidate = 0, Station = 0 });
            sim.Execute(new HireCandidateCommand { BusinessId = "lemonade", Candidate = 0, Station = 1 });
            var worker = sim.State.Businesses["lemonade"].Stations[0].Workers[0];
            sim.Execute(new PromoteManagerCommand { BusinessId = "lemonade", WorkerId = worker.Id });
            sim.Execute(new BuyShopItemCommand { ItemId = "lemon_parasol" });
            sim.Advance(300);
            sim.State.Money = 12345.678;
            return sim;
        }

        private static string Canonical(GameState s) => JsonConvert.SerializeObject(s, new Newtonsoft.Json.Converters.StringEnumConverter());

        private static long Now => 1_800_000_000L;

        [Test]
        public void RoundTripKeepsTheWholeGame()
        {
            var sim = MidGame();
            Assert.IsNotNull(sim.State.Businesses["lemonade"].Manager, "La partida de prueba debería tener gerente");
            string json = SaveCodec.Serialize(sim.State, Now, 4321.5);
            Assert.IsTrue(SaveCodec.TryDeserialize(json, out var data, out var error), error);
            Assert.AreEqual(GameInfo.SaveVersion, data.Version);
            Assert.AreEqual(Now, data.SavedAtUnix);
            Assert.AreEqual(4321.5, data.PlaySeconds, 1e-9);
            Assert.AreEqual(Canonical(sim.State), Canonical(data.State));
            Assert.IsTrue(data.State.OwnedItems.Contains("lemon_parasol"));
            Assert.AreEqual(sim.State.Businesses["lemonade"].Manager.Id, data.State.Businesses["lemonade"].Manager.Id);
        }

        [Test]
        public void VersionOneBareStateMigrates()
        {
            var sim = MidGame();
            var bare = JObject.FromObject(sim.State);
            bare["Version"] = 1;
            bare.Remove("OwnedItems");
            bare.Remove("Vehicles");
            Assert.IsTrue(SaveCodec.TryDeserialize(bare.ToString(), out var data, out var error), error);
            Assert.AreEqual(GameInfo.SaveVersion, data.Version);
            Assert.AreEqual(GameInfo.SaveVersion, data.State.Version);
            Assert.IsNotNull(data.State.OwnedItems);
            Assert.IsNotNull(data.State.Vehicles);
            Assert.AreEqual(0L, data.SavedAtUnix);
            Assert.AreEqual(12345.678, data.State.Money, 1e-9);
        }

        [Test]
        public void FutureVersionIsRejected()
        {
            var root = JObject.Parse(SaveCodec.Serialize(TestData.NewSim().State, Now, 0));
            root["Version"] = GameInfo.SaveVersion + 1;
            Assert.IsFalse(SaveCodec.TryDeserialize(root.ToString(), out _, out var error));
            Assert.AreEqual("version", error);
        }

        [Test]
        public void TamperedFileFailsTheChecksum()
        {
            var root = JObject.Parse(SaveCodec.Serialize(MidGame().State, Now, 0));
            root["State"]["Money"] = 1e12;
            Assert.IsFalse(SaveCodec.TryDeserialize(root.ToString(), out var data, out var error));
            Assert.AreEqual("checksum", error);
            Assert.IsNull(data);
        }

        [Test]
        public void BrokenFilesAreRejectedWithoutExceptions()
        {
            string good = SaveCodec.Serialize(MidGame().State, Now, 0);
            foreach (var bad in new[] { null, "", "   ", "null", "[]", "42", "{", "{}", "garbage!!", good.Substring(0, good.Length / 2), good + "{}", "{\"State\":null,\"Version\":2}" })
            {
                bool ok = true;
                Assert.DoesNotThrow(() => ok = SaveCodec.TryDeserialize(bad, out _, out _), "Lanzó con: " + bad);
                Assert.IsFalse(ok, "Aceptó un archivo roto: " + (bad == null ? "null" : bad.Length > 40 ? bad.Substring(0, 40) : bad));
            }
        }

        [Test]
        public void ImpossibleValuesAreRejected()
        {
            var sim = MidGame();
            sim.State.Money = double.NaN;
            Assert.IsFalse(SaveCodec.TryDeserialize(SaveCodec.Serialize(sim.State, Now, 0), out _, out var error));
            Assert.AreEqual("values", error);
        }

        [Test]
        public void StoreRotatesThreeCopiesAndLeavesNoTemp()
        {
            var store = new SaveStore(dir, 900);
            var sim = MidGame();
            for (int i = 1; i <= 4; i++)
            {
                sim.State.Money = i;
                store.Save(1, SaveCodec.Serialize(sim.State, Now + i, i));
            }
            Assert.IsTrue(File.Exists(store.MainPath(1)));
            Assert.IsTrue(File.Exists(store.BackupPath(1, 1)));
            Assert.IsTrue(File.Exists(store.BackupPath(1, 2)));
            Assert.AreEqual(3, Directory.GetFiles(store.Directory).Length, "Solo el principal y dos copias");
            Assert.IsTrue(store.TryLoad(1, out var data, out bool recovered));
            Assert.IsFalse(recovered);
            Assert.AreEqual(4.0, data.State.Money, 1e-9);
            SaveCodec.TryDeserialize(File.ReadAllText(store.BackupPath(1, 1)), out var b1, out _);
            SaveCodec.TryDeserialize(File.ReadAllText(store.BackupPath(1, 2)), out var b2, out _);
            Assert.AreEqual(3.0, b1.State.Money, 1e-9);
            Assert.AreEqual(2.0, b2.State.Money, 1e-9);
        }

        [Test]
        public void CorruptMainRecoversFromBackup()
        {
            var store = new SaveStore(dir, 900);
            var sim = MidGame();
            sim.State.Money = 100;
            store.Save(0, SaveCodec.Serialize(sim.State, Now, 0));
            sim.State.Money = 200;
            store.Save(0, SaveCodec.Serialize(sim.State, Now + 60, 60));
            File.WriteAllText(store.MainPath(0), "{ \"Version\": 2, \"State\": { \"Mon");
            Assert.IsTrue(store.TryLoad(0, out var data, out bool recovered));
            Assert.IsTrue(recovered);
            Assert.AreEqual(100.0, data.State.Money, 1e-9);

            // Guardar encima de un principal roto no borra la copia buena.
            sim.State.Money = 300;
            store.Save(0, SaveCodec.Serialize(sim.State, Now + 120, 120));
            Assert.IsTrue(store.TryLoad(0, out data, out recovered));
            Assert.IsFalse(recovered);
            Assert.AreEqual(300.0, data.State.Money, 1e-9);
            Assert.IsTrue(SaveCodec.TryDeserialize(File.ReadAllText(store.BackupPath(0, 1)), out _, out _));
        }

        [Test]
        public void AllCopiesCorruptFailsAndShowsCorruptSlot()
        {
            var store = new SaveStore(dir, 900);
            Directory.CreateDirectory(store.Directory);
            File.WriteAllText(store.MainPath(2), "nope");
            File.WriteAllText(store.BackupPath(2, 1), "{");
            File.WriteAllText(store.BackupPath(2, 2), "");
            Assert.IsFalse(store.TryLoad(2, out var data, out _));
            Assert.IsNull(data);
            var slots = store.ListSlots();
            Assert.AreEqual(SaveStore.SlotCount, slots.Length);
            Assert.IsTrue(slots[2].Exists);
            Assert.IsTrue(slots[2].Corrupt);
            Assert.IsFalse(slots[0].Exists);
        }

        [Test]
        public void SlotInfoAndDelete()
        {
            var store = new SaveStore(dir, 900);
            var sim = MidGame();
            store.Save(0, SaveCodec.Serialize(sim.State, Now, 99));
            store.Save(0, SaveCodec.Serialize(sim.State, Now + 1, 100));
            var info = store.ListSlots()[0];
            Assert.IsTrue(info.Exists);
            Assert.IsFalse(info.Corrupt);
            Assert.AreEqual(Now + 1, info.SavedAtUnix);
            Assert.AreEqual(100.0, info.PlaySeconds, 1e-9);
            Assert.AreEqual(12345.678, info.Money, 1e-9);
            Assert.AreEqual((int)Math.Floor(sim.State.Time / 900), info.Day);
            store.Delete(0);
            Assert.IsFalse(store.ListSlots()[0].Exists);
            Assert.IsFalse(store.TryLoad(0, out _, out _));
            Assert.IsFalse(store.TryLoad(7, out _, out _), "Ranura fuera de rango: false, sin excepción");
        }

        [Test]
        public void SerializingABigGameIsFast()
        {
            var sim = MidGame();
            sim.State.Money = 1e12;
            foreach (var def in sim.Data.Businesses)
            {
                if (!sim.State.Businesses.ContainsKey(def.Id)) sim.State.Businesses[def.Id] = GameSimulation.CreateBusinessState(def);
                var st = sim.State.Businesses[def.Id];
                foreach (var s in st.Stations)
                    for (int i = 0; i < 6; i++) s.Workers.Add(new WorkerState { Id = def.Id + s.Id + i, Name = "Nombre Apellido", TraitId = "lazy", SalaryPerDay = 100 });
            }
            SaveCodec.Serialize(sim.State, Now, 0); // calentar
            var sw = Stopwatch.StartNew();
            string json = SaveCodec.Serialize(sim.State, Now, 0);
            sw.Stop();
            Assert.Less(sw.Elapsed.TotalMilliseconds, 50.0, "Guardar debería tardar menos de 50 ms (§20.3)");
            Assert.IsTrue(SaveCodec.TryDeserialize(json, out _, out var error), error);
        }

        // ------------------------------------------------------------------ offline (§13)

        [Test]
        public void OfflineWithoutManagerEarnsNothing()
        {
            var sim = TestData.NewSim(3);
            sim.State.Money = 1e6;
            sim.Execute(new HireCandidateCommand { BusinessId = "lemonade", Candidate = 0, Station = 0 });
            var r = OfflineModel.Compute(sim.Data, sim.State, 3600);
            Assert.IsTrue(r.HasReport);
            Assert.AreEqual(0.0, r.Revenue, 1e-9);
            Assert.AreEqual(0.0, r.Wages, 1e-9, "Sin gerente el negocio está cerrado: no paga sueldos offline");
            Assert.AreEqual(0, r.Lines.Count);
        }

        [Test]
        public void OfflineWithManagerMatchesTheDailyAverage()
        {
            var sim = MidGame();
            var r = OfflineModel.Compute(sim.Data, sim.State, 3600);
            Assert.AreEqual(3600.0, r.CountedSeconds, 1e-9);
            Assert.Greater(r.Revenue, 0.0);
            Assert.AreEqual(1, r.Lines.Count);
            Assert.AreEqual("lemonade", r.Lines[0].BusinessId);

            // Ingreso medio de un día de juego jugado de verdad (sin clima ni Toque del Jefe) por segundo.
            var probe = TestData.NewSim(7);
            probe.State.Businesses.Clear();
            probe.State.Businesses["lemonade"] = sim.State.Businesses["lemonade"];
            probe.State.OwnedItems.AddRange(sim.State.OwnedItems);
            probe.State.WeatherId = null;
            double day = sim.Data.Economy.SecondsPerGameDay;
            double sum = 0;
            int n = 900;
            for (int i = 0; i < n; i++)
            {
                probe.State.Time = (i + 0.5) * day / n;
                sum += Lemons.Core.Economy.EconomyModel.Flow(sim.Data, sim.Data.Business("lemonade"), probe.State.Businesses["lemonade"], probe.State).Revenue;
            }
            double expected = sum / n * 3600;
            Assert.AreEqual(expected, r.Revenue, expected * 0.03, "El offline debería ser el ingreso medio del día por el tiempo fuera");
            Assert.AreEqual(sim.Data.Economy.TaxRate * Math.Max(0, r.Revenue - r.Wages - r.Supplies), r.Taxes, 1e-6);
            Assert.AreEqual(r.Revenue - r.Wages - r.Supplies - r.Taxes, r.Net, 1e-6);
            Assert.Greater(r.Wages, 0.0, "El gerente cobra también mientras no estás");
        }

        [Test]
        public void OfflineIsCappedAtTheLimit()
        {
            var sim = MidGame();
            double cap = sim.Data.Economy.OfflineCapHours * 3600;
            var full = OfflineModel.Compute(sim.Data, sim.State, cap);
            var week = OfflineModel.Compute(sim.Data, sim.State, 7 * 24 * 3600);
            Assert.AreEqual(cap, week.CountedSeconds, 1e-9);
            Assert.IsTrue(week.Capped);
            Assert.IsFalse(full.Capped);
            Assert.AreEqual(full.Revenue, week.Revenue, 1e-6);
        }

        [Test]
        public void ShortAbsenceGivesNoReport()
        {
            var sim = MidGame();
            var r = OfflineModel.Compute(sim.Data, sim.State, sim.Data.Economy.OfflineMinSeconds - 1);
            Assert.IsFalse(r.HasReport);
            double money = sim.State.Money;
            sim.ApplyOffline(r);
            Assert.AreEqual(money, sim.State.Money, 1e-9);
            Assert.IsFalse(OfflineModel.Compute(sim.Data, sim.State, double.NaN).HasReport);
            Assert.IsFalse(OfflineModel.Compute(sim.Data, sim.State, -50).HasReport);
        }

        [Test]
        public void ApplyOfflineAddsMoneyAndPublishes()
        {
            var sim = MidGame();
            var r = OfflineModel.Compute(sim.Data, sim.State, 7200);
            double money = sim.State.Money, time = sim.State.Time, earned = sim.State.TotalEarned;
            OfflineReport seen = null;
            sim.Events.Subscribe<Lemons.Core.Events.OfflineAppliedEvent>(e => seen = e.Report);
            sim.ApplyOffline(r);
            Assert.AreSame(r, seen);
            Assert.AreEqual(Math.Max(0, money + r.Net), sim.State.Money, 1e-6);
            Assert.AreEqual(earned + r.Revenue, sim.State.TotalEarned, 1e-6);
            Assert.AreEqual(time, sim.State.Time, 1e-9, "El reloj de juego no avanza offline");
            Assert.That(r.CommentIndex >= 0 && r.CommentIndex < OfflineModel.CommentCount);
        }

        [Test]
        public void ApplyOfflineNeverMakesMoneyNegative()
        {
            var sim = MidGame();
            sim.State.Money = 10;
            var r = new OfflineReport { AwaySeconds = 3600, CountedSeconds = 3600, Revenue = 5, Wages = 500, Net = -495 };
            sim.ApplyOffline(r);
            Assert.AreEqual(0.0, sim.State.Money, 1e-9);
            Assert.That(OfflineModel.Compute(sim.Data, sim.State, 3600).CommentIndex < OfflineModel.CommentCount);
        }

        [Test]
        public void LosingMoneyPicksAGrumpyComment()
        {
            var sim = MidGame();
            var st = sim.State.Businesses["lemonade"];
            st.Price = sim.Data.Economy.PriceMax;
            st.Manager.SalaryPerDay = 1e9;
            var r = OfflineModel.Compute(sim.Data, sim.State, 3600);
            Assert.Less(r.Net, 0.0);
            Assert.Less(r.CommentIndex, 2);
        }
    }
}

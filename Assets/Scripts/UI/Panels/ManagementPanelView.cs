using System;
using System.Collections.Generic;
using System.Text;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Simulation;
using Lemons.Core.Staff;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    /// <summary>
    /// Panel de gestión v1 (§14.2): pestañas Negocios y Empleados. Lee el estado de la simulación y solo emite
    /// comandos; nunca cambia el estado por su cuenta (§20.3).
    /// Se reconstruye cuando cambia la "forma" de lo que enseña (gente, máquinas, huelga, idioma);
    /// el resto de números se refrescan cada fotograma con pequeños actualizadores.
    /// </summary>
    public sealed class ManagementPanelView
    {
        public enum Tab { Business, Staff, City }

        public event Action<ICommand> Command;
        public event Action CloseRequested;
        /// <summary>Se ha pulsado un negocio de la lista (el controlador decide qué ficha enseñar).</summary>
        public event Action<string> BusinessSelected;

        public readonly VisualElement Root;
        private readonly VisualElement window, tabs, body;
        private readonly Label title;
        private readonly Button closeButton;
        private readonly TooltipLayer tips;
        private readonly List<Action> updaters = new List<Action>();

        private Tab tab = Tab.Business;
        private int buyCount = 1;
        private string shape;
        private GameSimulation sim;
        private string businessId;
        private bool languageChanged;
        private bool focusTab;

        public ManagementPanelView(VisualElement root)
        {
            Root = new VisualElement { name = "mgmt" };
            root.Add(Root);
            window = new VisualElement { name = "mgmt-window" };
            Root.Add(window);
            var header = new VisualElement { name = "mgmt-header" };
            window.Add(header);
            title = new Label { name = "mgmt-title" };
            header.Add(title);
            tabs = new VisualElement { name = "mgmt-tabs" };
            header.Add(tabs);
            closeButton = new Button(() => CloseRequested?.Invoke()) { name = "mgmt-close" };
            header.Add(closeButton);
            body = new ScrollView(ScrollViewMode.Vertical) { name = "mgmt-body", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            window.Add(body);
            tips = new TooltipLayer(Root);
            // Con mando, lo que gana el foco se desplaza a la vista.
            body.RegisterCallback<FocusInEvent>(e => { if (e.target is VisualElement v && v != body && body is ScrollView sv) sv.ScrollTo(v); }, TrickleDown.TrickleDown);
            Root.style.display = DisplayStyle.None;
            Loc.Changed += () => languageChanged = true;
        }

        public bool Visible => Root.style.display == DisplayStyle.Flex;
        public Tab Current => tab;

        public void Show(Tab which)
        {
            tab = which;
            shape = null;
            Root.style.display = DisplayStyle.Flex;
        }

        public void Hide()
        {
            Root.style.display = DisplayStyle.None;
            tips.HideAll();
        }

        /// <summary>LB/RB: pestaña anterior o siguiente, y el foco va a la pestaña.</summary>
        public void CycleTab(int dir)
        {
            int count = sim != null && sim.Data.City != null ? 3 : 2;
            SetTab((Tab)(((int)tab + dir + count) % count));
            focusTab = true;
        }

        public void SetTab(Tab which)
        {
            if (tab == which) return;
            tab = which;
            shape = null;
        }

        /// <summary>Llamar cada fotograma mientras esté abierto.</summary>
        public void Refresh(GameSimulation simulation, string business, string closeKey)
        {
            if (!Visible) return;
            sim = simulation;
            businessId = business;
            if (!sim.TryGetBusiness(businessId, out var def, out var st)) return;
            string newShape = Shape(def, st);
            if (newShape != shape || languageChanged)
            {
                languageChanged = false;
                shape = newShape;
                Build(def, st, closeKey);
            }
            foreach (var u in updaters) u();
        }

        private string Shape(BusinessDef def, BusinessState st)
        {
            var sb = new StringBuilder();
            sb.Append(tab).Append('|').Append(buyCount).Append('|').Append(st.Strike).Append('|').Append(st.Manager?.Id);
            foreach (var s in st.Stations)
            {
                sb.Append('|').Append(s.HasMachine ? 'M' : '-');
                foreach (var w in s.Workers) sb.Append(',').Append(w.Id);
            }
            sb.Append('|');
            foreach (var c in st.Candidates) sb.Append(c.Look).Append(',');
            foreach (var kv in sim.State.Businesses) sb.Append(kv.Key);
            if (tab == Tab.City)
            {
                sb.Append('|').Append(sim.CanBribe);
                foreach (var d in sim.State.Districts) sb.Append(d).Append(',');
                foreach (var v in sim.State.Vehicles) sb.Append(v).Append(',');
            }
            return sb.ToString();
        }

        private void Send(ICommand cmd) => Command?.Invoke(cmd);

        // ------------------------------------------------------------------ construcción

        private void Build(BusinessDef def, BusinessState st, string closeKey)
        {
            // Recordar qué tenía el foco (con mando) para devolverlo tras reconstruir.
            var focused = Root.panel?.focusController?.focusedElement as VisualElement;
            string focusName = null;
            int focusIndex = -1;
            if (focused != null && window.Contains(focused))
            {
                focusName = string.IsNullOrEmpty(focused.name) ? null : focused.name;
                focusIndex = Focusables().IndexOf(focused);
            }
            BuildInner(def, st, closeKey);
            if (focusTab) { focusTab = false; focusName = "tab-" + tab; }
            if (focusName == null && focusIndex < 0) return;
            window.schedule.Execute(() =>
            {
                VisualElement target = focusName != null ? window.Q(focusName) : null;
                if (target == null && focusIndex >= 0)
                {
                    var all = Focusables();
                    if (all.Count > 0) target = all[System.Math.Min(focusIndex, all.Count - 1)];
                }
                target?.Focus();
            });
        }

        private System.Collections.Generic.List<VisualElement> Focusables()
        {
            var list = new System.Collections.Generic.List<VisualElement>();
            window.Query<VisualElement>().Where(v => v.focusable && v.canGrabFocus && v.resolvedStyle.display != DisplayStyle.None).ForEach(list.Add);
            return list;
        }

        private void BuildInner(BusinessDef def, BusinessState st, string closeKey)
        {
            updaters.Clear();
            tips.HideAll();
            body.Clear();
            title.text = Loc.T("panel.title");
            closeButton.text = Loc.T("panel.close", closeKey);
            tabs.Clear();
            AddTab(Tab.Business, "panel.tab.business");
            AddTab(Tab.Staff, "panel.tab.staff");
            if (sim.Data.City != null) AddTab(Tab.City, "panel.tab.city");
            if (tab == Tab.Business) BuildBusiness(def, st);
            else if (tab == Tab.Staff) BuildStaff(def, st);
            else BuildCity();
        }

        private void AddTab(Tab which, string key)
        {
            var b = new Button(() => SetTab(which)) { text = Loc.T(key), name = "tab-" + which };
            b.AddToClassList("mgmt-tab");
            if (tab == which) b.AddToClassList("active");
            tabs.Add(b);
        }

        private static VisualElement Row(VisualElement parent, string cls = null)
        {
            var r = new VisualElement();
            r.AddToClassList("row");
            if (cls != null) r.AddToClassList(cls);
            parent.Add(r);
            return r;
        }

        private static Label Text(VisualElement parent, string text, string cls = null)
        {
            var l = new Label(text);
            if (cls != null) l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        private Button Btn(VisualElement parent, Action click, string cls = null)
        {
            var b = new Button(click);
            if (cls != null) b.AddToClassList(cls);
            parent.Add(b);
            return b;
        }

        private static VisualElement Section(VisualElement parent, string heading)
        {
            var s = new VisualElement();
            s.AddToClassList("section");
            parent.Add(s);
            if (heading != null) Text(s, heading, "section-title");
            return s;
        }

        // ------------------------------------------------------------------ pestaña Negocios

        private void BuildBusiness(BusinessDef def, BusinessState st)
        {
            var layout = Row(body, "biz-layout");
            var list = new VisualElement { name = "biz-list" };
            layout.Add(list);
            foreach (var kv in sim.State.Businesses)
            {
                var item = new Button();
                string id = kv.Key;
                item.clicked += () => { BusinessSelected?.Invoke(id); shape = null; };
                item.name = "biz-" + id;
                item.AddToClassList("biz-item");
                if (kv.Key == businessId) item.AddToClassList("selected");
                list.Add(item);
                var bdef = sim.Data.Business(kv.Key);
                var bst = kv.Value;
                Text(item, Loc.T("biz." + kv.Key), "biz-name");
                var line = Row(item);
                var dot = new VisualElement();
                dot.AddToClassList("status-dot");
                line.Add(dot);
                var status = Text(line, "", "biz-status");
                var income = Text(item, "", "biz-income");
                updaters.Add(() =>
                {
                    var flow = EconomyModel.Flow(sim.Data, bdef, bst, sim.State);
                    string s = Status(bdef, bst, flow);
                    status.text = Loc.T("biz.status." + s);
                    dot.EnableInClassList("bad", s == "losing" || s == "strike");
                    dot.EnableInClassList("warn", s == "warning" || s == "idle" || s == "closed");
                    income.text = Loc.T("biz.perSecond", Loc.Money(flow.Profit));
                });
            }

            var card = new VisualElement { name = "biz-card" };
            layout.Add(card);
            Text(card, Loc.T("biz." + def.Id), "card-title");

            // Números clave, cada uno con su explicación.
            var stats = Row(card, "stats");
            Stat(stats, "biz.sales", "tip.sales", f => Loc.T("biz.perSecond", Loc.Num(f.Sales, "0.00")), def, st);
            Stat(stats, "biz.demand", "tip.demand", f => Loc.T("biz.perSecond", Loc.Num(f.Demand, "0.00")), def, st);
            Stat(stats, "biz.capacity", "tip.capacity", f => Loc.T("biz.perSecond", Loc.Num(f.Capacity, "0.00")), def, st);
            Stat(stats, "biz.profit", "tip.profit", f => Loc.T("biz.perSecond", Loc.Money(f.Profit)), def, st);

            // Cantidad a comprar.
            var amounts = Row(card, "amounts");
            Text(amounts, Loc.T("biz.buyAmount"), "label");
            foreach (int n in new[] { 1, 10, 100, -1 })
            {
                int count = n;
                var b = Btn(amounts, () => { buyCount = count; shape = null; }, "amount");
                b.text = count < 0 ? Loc.T("buy.max") : "×" + count;
                if (buyCount == count) b.AddToClassList("active");
            }

            for (int i = 0; i < def.Stations.Count; i++) StationRow(card, def, st, i);

            // Precio.
            var priceRow = Row(card, "price-row");
            var priceLabel = Text(priceRow, Loc.T("biz.price"), "label");
            tips.Attach(priceLabel, () => Loc.T("tip.price"));
            var econ = sim.Data.Economy;
            var slider = new Slider((float)econ.PriceMin, (float)econ.PriceMax) { value = (float)st.Price, name = "price" };
            slider.AddToClassList("grow");
            priceRow.Add(slider);
            var readout = Text(priceRow, "", "readout");
            slider.RegisterValueChangedCallback(e => Send(new SetPriceCommand { BusinessId = def.Id, Price = Math.Round(e.newValue * 20) / 20.0 }));
            updaters.Add(() => readout.text = Loc.T("biz.priceReadout", Loc.Num(st.Price, "0.00"),
                Loc.Money(EconomyModel.RevenuePerSale(sim.Data, def, st, sim.State))));

            // Gerente.
            var mgr = Section(card, Loc.T("biz.manager"));
            var mgrRow = Row(mgr);
            if (st.Manager != null)
            {
                var face = new FaceView(st.Manager.Look, 48);
                face.Set(st.Manager.Look, (float)st.Manager.Morale, true);
                mgrRow.Add(face);
                Text(mgrRow, Loc.T("biz.managerHas", DisplayName(st.Manager), Loc.T("manager." + def.Id)), "wrap");
            }
            else
            {
                double cost = sim.Data.Staff?.Manager.CostByBusiness[def.Id] ?? 0;
                Text(mgrRow, Loc.T("biz.managerNone", Loc.Money(cost)), "wrap");
            }
        }

        private string Status(BusinessDef def, BusinessState st, BusinessFlow flow)
        {
            if (st.Strike == StrikeStatus.Striking) return "strike";
            if (st.Strike == StrikeStatus.Warning) return "warning";
            if (st.CountWorkers() == 0 && !st.Stations.Exists(s => s.HasMachine)) return "idle";
            if (flow.Demand <= 0) return "closed";
            if (flow.IsLosingMoney) return "losing";
            return "ok";
        }

        private void Stat(VisualElement parent, string key, string tipKey, Func<BusinessFlow, string> value, BusinessDef def, BusinessState st)
        {
            var box = new VisualElement();
            box.AddToClassList("stat");
            parent.Add(box);
            Text(box, Loc.T(key), "stat-name");
            var v = Text(box, "", "stat-value");
            box.focusable = true;
            tips.Attach(box, () => Loc.T(tipKey));
            updaters.Add(() => v.text = value(EconomyModel.Flow(sim.Data, def, st, sim.State)));
        }

        private void StationRow(VisualElement parent, BusinessDef def, BusinessState st, int index)
        {
            var sdef = def.Stations[index];
            var sst = st.Stations[index];
            var row = Row(parent, "station");
            var info = new VisualElement();
            info.AddToClassList("station-info");
            row.Add(info);
            var nameLine = Row(info);
            Text(nameLine, Loc.T("stationName." + sdef.Id), "station-name");
            var level = Text(nameLine, "", "station-level");
            var flag = Text(nameLine, Loc.T("st.bottleneck"), "bottleneck-flag");
            tips.Attach(flag, () => Loc.T("tip.bottleneck"));
            var speed = Text(info, "", "small");
            var people = Text(info, "", "small");

            var machine = Btn(row, () => Send(new BuyMachineCommand { BusinessId = def.Id, Station = index }), "machine");
            machine.text = sst.HasMachine ? Loc.T("st.machineHas") : Loc.T("st.machineBuy", Loc.Money(sdef.MachineCost));
            machine.SetEnabled(!sst.HasMachine);
            tips.Attach(machine, () => Loc.T("tip.machine", Loc.Num(sdef.MachineMult, "0.#"), Loc.Money(sdef.MachineUpkeepPerDay)));

            var buy = Btn(row, () => Send(new BuyLevelCommand { BusinessId = def.Id, Station = index, Count = buyCount }), "buy");

            updaters.Add(() =>
            {
                var c = sim.Data.Economy;
                level.text = Loc.T("st.level", sst.Level);
                EconomyModel.BusinessCapacity(sim.Data, def, st, out int bottleneck);
                bool isBottleneck = bottleneck == index && (st.CountWorkers() > 0 || st.Stations.Exists(s => s.HasMachine));
                row.EnableInClassList("is-bottleneck", isBottleneck);
                // Parpadeo suave del cuello de botella (§6.2).
                row.EnableInClassList("blink", isBottleneck && (int)(Time.unscaledTime * 2) % 2 == 0);
                flag.style.display = isBottleneck ? DisplayStyle.Flex : DisplayStyle.None;
                double cap = StationCapacityNow(def, st, index);
                speed.text = Loc.T("st.speed", Loc.Num(cap, "0.00"));
                people.text = sst.Workers.Count > 0 || sst.HasMachine || st.CountWorkers() == 0
                    ? Loc.T("st.workers", sst.Workers.Count)
                    : Loc.T("st.covered");

                int count = buyCount < 0 ? Math.Max(1, CostMath.MaxAffordable(sdef.LevelCostBase, def.CostRate, sst.Level - 1, sim.State.Money)) : buyCount;
                double cost = CostMath.BulkCost(sdef.LevelCostBase, def.CostRate, sst.Level - 1, count);
                buy.text = count == 1 ? Loc.T("st.levelBuyOne", Loc.Money(cost)) : Loc.T("st.levelBuy", count, Loc.Money(cost));
                buy.SetEnabled(cost <= sim.State.Money);
                if (!sst.HasMachine) machine.SetEnabled(sdef.MachineCost <= sim.State.Money);
            });
        }

        /// <summary>Capacidad de una estación tal y como la ve el negocio (incluye cobertura y máquina sola).</summary>
        private double StationCapacityNow(BusinessDef def, BusinessState st, int i)
        {
            var work = sim.Data.Staff?.Work;
            double staffed = 0;
            foreach (var s in st.Stations) staffed += StaffModel.StationWorkforce(sim.Data, s);
            var sst = st.Stations[i];
            double wf = StaffModel.StationWorkforce(sim.Data, sst);
            if (wf <= 0 && work != null) wf = sst.HasMachine ? work.MachineSoloWorkforce : work.CoverShare * staffed;
            double cap = EconomyModel.LevelSpeedMult(sim.Data.Economy, def.Stations[i], sst.Level) * (sst.HasMachine ? def.Stations[i].MachineMult : 1) * wf / def.Stations[i].BaseTime;
            if (st.Overtime && work != null) cap *= work.OvertimeCapacityMult;
            return st.Strike == StrikeStatus.Striking ? 0 : cap;
        }

        // ------------------------------------------------------------------ pestaña Ciudad

        /// <summary>§5.1: permisos de barrio (o el sobre), locales por abrir y vehículos.</summary>
        private void BuildCity()
        {
            var city = sim.Data.City;
            var permits = city.Permits;
            var districts = new List<DistrictDef>(city.DistrictDefs);
            districts.Sort((a, b) => a.Index.CompareTo(b.Index));

            var sec = Section(body, Loc.T("city.districts"));
            Text(sec, Loc.T("city.districtsHelp"), "muted");
            foreach (var d in districts)
            {
                var district = d;
                bool open = sim.DistrictOpen(d.Id);
                var box = new VisualElement();
                box.AddToClassList("district");
                box.EnableInClassList("open", open);
                sec.Add(box);
                var head = Row(box);
                Text(head, Loc.T("district." + d.Id), "district-name");
                Text(head, Loc.T(open ? "city.open" : "city.locked"), open ? "district-open" : "district-locked");
                var spacer = new VisualElement();
                spacer.AddToClassList("grow");
                head.Add(spacer);
                if (!open)
                {
                    double cost = sim.PermitCost(d, false);
                    var buy = Btn(head, () => Send(new BuyPermitCommand { DistrictId = district.Id }), "permit");
                    buy.name = "permit-" + d.Id;
                    buy.text = Loc.T("city.permit", Loc.Money(cost));
                    tips.Attach(buy, () => Loc.T("tip.permit"));
                    updaters.Add(() => buy.SetEnabled(sim.State.Money >= cost));
                    if (permits != null && sim.CanBribe)
                    {
                        double bribe = sim.PermitCost(d, true);
                        var envelope = Btn(head, () => Send(new BuyPermitCommand { DistrictId = district.Id, Bribe = true }), "bribe");
                        envelope.name = "bribe-" + d.Id;
                        envelope.text = Loc.T("city.bribe", Loc.Money(bribe));
                        tips.Attach(envelope, () => Loc.T("tip.bribe", -permits.BribeReputation));
                        updaters.Add(() => envelope.SetEnabled(sim.State.Money >= bribe));
                    }
                }
                foreach (var bid in d.Businesses)
                {
                    var bdef = sim.Data.Business(bid);
                    if (bdef == null) continue;
                    var line = Row(box, "district-biz");
                    Text(line, Loc.T("biz." + bid), "grow");
                    if (sim.State.Businesses.ContainsKey(bid)) { Text(line, Loc.T("city.bizOpen"), "district-open"); continue; }
                    if (!city.PlayableBusinesses.Contains(bid)) { Text(line, Loc.T("city.bizSoon"), "muted"); continue; }
                    if (!open) { Text(line, Loc.T("city.bizNeedsPermit"), "muted"); continue; }
                    string id = bid;
                    var unlock = Btn(line, () => Send(new UnlockBusinessCommand { BusinessId = id }), "unlock");
                    unlock.name = "unlock-" + bid;
                    unlock.text = Loc.T("city.bizBuy", Loc.Money(bdef.UnlockCost));
                    updaters.Add(() => unlock.SetEnabled(sim.State.Money >= bdef.UnlockCost));
                }
            }

            var veh = Section(body, Loc.T("city.vehicles"));
            foreach (var v in sim.Data.Vehicles)
            {
                var vdef = v;
                var line = Row(veh, "vehicle");
                Text(line, Loc.T("vehicle." + v.Id), "label");
                Text(line, Loc.T("city.vehicleSpeed", Loc.Num(v.Speed, "0")), "grow");
                if (sim.State.Vehicles.Contains(v.Id)) { Text(line, Loc.T("city.vehicleOwned"), "district-open"); continue; }
                if (!sim.DistrictOpen(v.RequiresDistrict)) { Text(line, Loc.T("city.vehicleNeeds", Loc.T("district." + v.RequiresDistrict)), "muted"); continue; }
                var buy = Btn(line, () => Send(new BuyVehicleCommand { VehicleId = vdef.Id }), "vehicle-buy");
                buy.name = "vehicle-" + v.Id;
                buy.text = Loc.T("city.vehicleBuy", Loc.Money(v.Cost));
                updaters.Add(() => buy.SetEnabled(sim.State.Money >= vdef.Cost));
            }
        }

        // ------------------------------------------------------------------ pestaña Empleados

        private void BuildStaff(BusinessDef def, BusinessState st)
        {
            var staff = sim.Data.Staff;
            if (staff == null) return;
            Text(body, Loc.T("biz." + def.Id), "card-title");

            if (st.Strike != StrikeStatus.None) StrikeBanner(def, st, staff);

            // Políticas.
            var pol = Section(body, Loc.T("staff.policies"));
            var wageRow = Row(pol, "policy");
            var wageLabel = Text(wageRow, Loc.T("staff.wage"), "label");
            tips.Attach(wageLabel, () => Loc.T("tip.wage"));
            var wage = new Slider((float)staff.Morale.WageMultMin * 100, (float)staff.Morale.WageMultMax * 100) { value = (float)st.WageMult * 100, name = "wage" };
            wage.AddToClassList("grow");
            wageRow.Add(wage);
            var wageReadout = Text(wageRow, "", "readout");
            wage.RegisterValueChangedCallback(e => Send(new SetStaffPolicyCommand { BusinessId = def.Id, WageMult = Math.Round(e.newValue / 5) * 5 / 100.0 }));
            updaters.Add(() => wageReadout.text = Loc.T("staff.wageReadout", Math.Round(st.WageMult * 100)));

            var toggles = Row(pol, "policy");
            var overtime = new Toggle(Loc.T("staff.overtime")) { value = st.Overtime, name = "overtime" };
            overtime.RegisterValueChangedCallback(e => Send(new SetStaffPolicyCommand { BusinessId = def.Id, Overtime = e.newValue }));
            toggles.Add(overtime);
            tips.Attach(overtime, () => Loc.T("tip.overtime", Math.Round((staff.Work.OvertimeCapacityMult - 1) * 100), staff.Morale.OvertimePenalty));
            var culture = new Toggle(Loc.T("staff.culture")) { value = st.CulturePerk, name = "culture" };
            culture.RegisterValueChangedCallback(e => Send(new SetStaffPolicyCommand { BusinessId = def.Id, CulturePerk = e.newValue }));
            toggles.Add(culture);
            tips.Attach(culture, () => Loc.T("tip.culture", staff.Morale.CulturePerkBonus, Loc.Money(staff.Morale.CulturePerkCostPerWorkerPerDay)));

            // Plantilla.
            var team = Section(body, Loc.T("staff.team", st.CountWorkers()));
            if (st.CountWorkers() == 0) Text(team, Loc.T("staff.empty"), "muted");
            var stationNames = new List<string>();
            foreach (var s in def.Stations) stationNames.Add(Loc.T("stationName." + s.Id));
            for (int i = 0; i < st.Stations.Count; i++)
                foreach (var w in st.Stations[i].Workers) WorkerRow(team, def, st, w, i, stationNames, staff);

            // Candidatos.
            var cands = Section(body, Loc.T("staff.candidates"));
            Text(cands, Loc.T("staff.renew"), "muted");
            var grid = Row(cands, "cand-grid");
            if (st.Candidates.Count == 0) Text(grid, Loc.T("staff.noCandidates"), "muted");
            for (int c = 0; c < st.Candidates.Count; c++) CandidateCard(grid, def, st, c, stationNames);
            var hh = Btn(cands, () => Send(new RefreshCandidatesCommand { BusinessId = def.Id }), "headhunter");
            hh.text = Loc.T("staff.headhunter", Loc.Money(staff.Candidates.HeadhunterCost));
            hh.name = "headhunter";
            updaters.Add(() => hh.SetEnabled(sim.State.Money >= staff.Candidates.HeadhunterCost));
        }

        private void StrikeBanner(BusinessDef def, BusinessState st, StaffData staff)
        {
            var banner = new VisualElement { name = "strike-banner" };
            body.Add(banner);
            bool striking = st.Strike == StrikeStatus.Striking;
            banner.EnableInClassList("striking", striking);
            Text(banner, Loc.T(striking ? "strike.on" : "strike.warning"), "strike-title");
            if (!striking) return;
            var cfg = staff.Strike;
            var options = Row(banner, "strike-options");
            var raise = Btn(options, () => Send(new ResolveStrikeCommand { BusinessId = def.Id, Option = StrikeOption.RaiseWages }), "strike-btn");
            raise.name = "strike-raise";
            raise.text = Loc.T("strike.raise", Math.Round(cfg.RaiseWageStep * 100));
            var pizza = Btn(options, () => Send(new ResolveStrikeCommand { BusinessId = def.Id, Option = StrikeOption.PizzaParty }), "strike-btn");
            pizza.name = "strike-pizza";
            pizza.text = Loc.T("strike.pizza", Loc.Money(cfg.PizzaCost));
            double machines = 0;
            for (int i = 0; i < st.Stations.Count; i++) if (!st.Stations[i].HasMachine) machines += def.Stations[i].MachineCost;
            var replace = Btn(options, () => Send(new ResolveStrikeCommand { BusinessId = def.Id, Option = StrikeOption.ReplaceWithMachines }), "strike-btn");
            replace.name = "strike-replace";
            replace.text = Loc.T("strike.replace", Loc.Money(machines));
            Text(banner, Loc.T("strike.wait"), "muted");
            updaters.Add(() =>
            {
                pizza.SetEnabled(sim.State.Money >= cfg.PizzaCost);
                replace.SetEnabled(sim.State.Money >= machines);
            });
        }

        private void WorkerRow(VisualElement parent, BusinessDef def, BusinessState st, WorkerState w, int station, List<string> stationNames, StaffData staff)
        {
            var row = Row(parent, "worker");
            var face = new FaceView(w.Look, 56);
            row.Add(face);
            var who = new VisualElement();
            who.AddToClassList("who");
            row.Add(who);
            Text(who, DisplayName(w), "person-name");
            var trait = Text(who, TraitName(w), "trait");
            tips.Attach(trait, () => TraitDesc(w));
            trait.focusable = true;
            Pips(who, w);

            var moraleBox = new VisualElement();
            moraleBox.AddToClassList("morale");
            row.Add(moraleBox);
            var ml = Text(moraleBox, Loc.T("staff.morale"), "small");
            tips.Attach(ml, () => Loc.T("tip.morale"));
            var bar = new VisualElement();
            bar.AddToClassList("bar");
            moraleBox.Add(bar);
            var fill = new VisualElement();
            fill.AddToClassList("bar-fill");
            bar.Add(fill);
            var salary = Text(moraleBox, "", "small");

            var move = new DropdownField(stationNames, station) { name = "station" };
            move.AddToClassList("station-pick");
            move.RegisterValueChangedCallback(_ => Send(new MoveWorkerCommand { BusinessId = def.Id, WorkerId = w.Id, Station = move.index }));
            row.Add(move);

            var actions = new VisualElement();
            actions.AddToClassList("actions");
            row.Add(actions);
            var fire = Btn(actions, () => Send(new FireWorkerCommand { BusinessId = def.Id, WorkerId = w.Id }), "danger");
            fire.text = Loc.T("staff.fire");
            if (st.Manager == null)
            {
                double cost = staff.Manager.CostByBusiness[def.Id];
                var promote = Btn(actions, () => Send(new PromoteManagerCommand { BusinessId = def.Id, WorkerId = w.Id }), "promote");
                promote.text = Loc.T("staff.promote", Loc.Money(cost));
                updaters.Add(() => promote.SetEnabled(sim.State.Money >= cost));
            }

            updaters.Add(() =>
            {
                face.Set(w.Look, (float)w.Morale);
                fill.style.width = Length.Percent((float)Math.Max(0, Math.Min(100, w.Morale)));
                fill.EnableInClassList("low", w.Morale < staff.Strike.Threshold + 10);
                salary.text = Loc.T("staff.salary", Loc.Money(StaffModel.WorkerSalaryPerDay(staff, st, w)));
            });
        }

        private void CandidateCard(VisualElement parent, BusinessDef def, BusinessState st, int index, List<string> stationNames)
        {
            var w = st.Candidates[index];
            var card = new VisualElement();
            card.AddToClassList("cand");
            if (w.IsCousin) card.AddToClassList("cousin");
            parent.Add(card);
            var top = Row(card);
            top.Add(new FaceView(w.Look, 64));
            var who = new VisualElement();
            who.AddToClassList("who");
            top.Add(who);
            Text(who, DisplayName(w), "person-name");
            var trait = Text(who, TraitName(w), "trait");
            trait.focusable = true;
            tips.Attach(trait, () => TraitDesc(w));
            Text(card, "“" + Quote(w) + "”", "quote");
            Pips(card, w);
            Text(card, Loc.T("staff.asks", Loc.Money(StaffModel.WorkerSalaryPerDay(sim.Data.Staff, st, w))), "small");
            var pick = new DropdownField(stationNames, SuggestedStation(def, st)) { name = "cand-station" };
            card.Add(pick);
            var hire = Btn(card, () => Send(new HireCandidateCommand { BusinessId = def.Id, Candidate = index, Station = pick.index }), "hire");
            hire.text = Loc.T("staff.hire");
            hire.name = "hire-" + index;
        }

        /// <summary>Primero una estación vacía; si no, el cuello de botella.</summary>
        private int SuggestedStation(BusinessDef def, BusinessState st)
        {
            for (int i = 0; i < st.Stations.Count; i++)
                if (st.Stations[i].Workers.Count == 0 && !st.Stations[i].HasMachine) return i;
            EconomyModel.BusinessCapacity(sim.Data, def, st, out int b);
            return Math.Max(0, b);
        }

        private void Pips(VisualElement parent, WorkerState w)
        {
            var box = Row(parent, "pips");
            Pip(box, "staff.speed", "tip.speed", w.Speed);
            Pip(box, "staff.kindness", "tip.kindness", w.Kindness);
            Pip(box, "staff.honesty", "tip.honesty", StaffModel.EffectiveHonesty(sim.Data.Staff, w));
        }

        private void Pip(VisualElement parent, string key, string tipKey, int value)
        {
            var g = new VisualElement();
            g.AddToClassList("pip-group");
            parent.Add(g);
            var name = Text(g, Loc.T(key), "pip-name");
            tips.Attach(g, () => Loc.T(tipKey));
            var dots = Row(g, "pip-dots");
            for (int i = 1; i <= 5; i++)
            {
                var d = new VisualElement();
                d.AddToClassList("pip");
                if (i <= value) d.AddToClassList("on");
                dots.Add(d);
            }
        }

        public static string DisplayName(WorkerState w) =>
            w.Name != null && w.Name.StartsWith("@") ? Loc.T(w.Name.Substring(1) + ".name") : w.Name;

        private static string TraitName(WorkerState w) => w.TraitId == null ? "" : Loc.T("trait." + w.TraitId);
        private static string TraitDesc(WorkerState w) => w.TraitId == null ? "" : Loc.T("trait." + w.TraitId + ".desc");
        private static string Quote(WorkerState w) => w.IsCousin ? Loc.T("cousin.2") : Loc.T("interview." + (int)((uint)w.Look % 10));
    }
}

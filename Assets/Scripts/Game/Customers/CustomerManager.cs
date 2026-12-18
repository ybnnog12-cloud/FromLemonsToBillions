using System;
using System.Collections.Generic;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Simulation;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.Customers
{
    /// <summary>
    /// Convierte la demanda de la simulación en clientes visibles (§6.2): llegan a su ritmo, hacen cola delante
    /// del mostrador y se van al ser servidos. Si la cola está llena, pasan de largo.
    /// </summary>
    public sealed class CustomerManager : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        /// <summary>Negocio al que sirve esta cola (vacío: el de la partida, el puesto de limonada).</summary>
        [SerializeField] private string businessId;
        /// <summary>Solo llegan clientes si el jugador anda cerca (ahorra CPU en una ciudad entera).</summary>
        [SerializeField] private Transform player;
        [SerializeField] private float activeRadius = 70f;
        [SerializeField] private Customer prefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Transform[] queueSlots;
        [SerializeField] private Transform counterLookAt;
        [SerializeField] private float walkSpeed = 1.7f;
        [SerializeField] private int maxPassersBy = 6;
        [SerializeField] private Color[] shirts = { Color.red };
        [SerializeField] private Color[] skins = { Color.white };
        [SerializeField] private Color[] hairs = { Color.black };
        /// <summary>Para el grito del cliente que se cansa de esperar (opcional).</summary>
        [SerializeField] private HudPresenter hud;
        [SerializeField] private int patienceLines = 6;

        private readonly List<Customer> queue = new List<Customer>();
        private readonly List<Customer> pool = new List<Customer>();
        private readonly ArrivalClock clock = new ArrivalClock();
        private System.Random rng;
        private int passersBy;
        private Customer waitingFront;
        private float waitingSince;

        /// <summary>Clientes que se han ido sin comprar por esperar demasiado.</summary>
        public int LostCustomers { get; private set; }
        public event Action<Customer> LostPatience;

        public string BusinessId => string.IsNullOrEmpty(businessId) ? boot.BusinessId : businessId;
        public int QueueLength => queue.Count;
        public int MaxQueue => Mathf.Min(queueSlots.Length, boot.Ctx.Data.Minigames.Customers.MaxQueue);

        /// <summary>Hay un cliente esperando en el mostrador.</summary>
        public bool CustomerAtCounter => queue.Count > 0 && queue[0].Arrived;
        public Customer Front => queue.Count > 0 ? queue[0] : null;

        public event Action<Customer, Vector3> Served;

        private void Start()
        {
            rng = new System.Random((int)(boot.Ctx.Sim.State.Seed & 0x7fffffff));
            boot.Ctx.Sim.Events.Subscribe<SaleEvent>(OnSale);
        }

        private void OnDestroy()
        {
            if (boot != null && boot.Ctx != null) boot.Ctx.Sim.Events.Unsubscribe<SaleEvent>(OnSale);
        }

        private void Update()
        {
            if (boot.Paused) return;
            var ctx = boot.Ctx;
            if (!ctx.Sim.State.Businesses.TryGetValue(BusinessId, out var st)) return;
            if (player != null && counterLookAt != null && (player.position - counterLookAt.position).sqrMagnitude > activeRadius * activeRadius) return;
            var def = ctx.Data.Business(BusinessId);
            double demand = EconomyModel.Demand(ctx.Data, def, st, ctx.Sim.State);
            int arrivals = clock.Advance(Time.deltaTime, demand);
            for (int i = 0; i < arrivals; i++) Arrive();
            CheckPatience();
        }

        /// <summary>§6.5 revisado: el primero de la cola espera un rato; si nadie le atiende, se va enfadado.</summary>
        private void CheckPatience()
        {
            double patience = boot.Ctx.Data.Minigames.Customers.PatienceSeconds + Lemons.Core.Shop.ShopModel.PatienceBonus(boot.Ctx.Data, boot.Ctx.Sim.State, BusinessId);
            var front = CustomerAtCounter ? queue[0] : null;
            if (front != waitingFront) { waitingFront = front; waitingSince = Time.time; }
            // Mientras el jugador atiende, el reloj no corre: el cliente ve que alguien está en ello.
            if (front == null || PlayerServing) { waitingSince = Time.time; return; }
            if (patience <= 0 || Time.time - waitingSince < patience) return;
            queue.RemoveAt(0);
            waitingFront = null;
            LostCustomers++;
            front.Angry = true;
            if (hud != null) hud.Speak(Loc.T("npc.customer"), Loc.T("patience." + rng.Next(patienceLines)), front, 2.5f);
            LostPatience?.Invoke(front);
            front.Leave(Pick(spawnPoints).position, false, Release);
            Reposition();
        }

        /// <summary>Hace llegar a un cliente ya (también lo usan las pruebas).</summary>
        public Customer Arrive()
        {
            if (queue.Count < MaxQueue)
            {
                var c = Take();
                c.Spawn(Pick(spawnPoints).position, walkSpeed);
                queue.Add(c);
                Reposition();
                return c;
            }
            if (passersBy >= maxPassersBy) return null;
            // Cola llena: pasa de largo hacia el otro extremo de la calle.
            var p = Take();
            int from = rng.Next(spawnPoints.Length);
            p.Spawn(spawnPoints[from].position, walkSpeed * 1.2f);
            passersBy++;
            p.Leave(spawnPoints[(from + 1) % spawnPoints.Length].position, false, c => { passersBy--; Release(c); });
            return p;
        }

        private void OnSale(SaleEvent e)
        {
            // Las ventas automáticas (empleados, M3) también atienden a la cola; las manuales las sirve el puesto.
            if (e.BusinessId != BusinessId || e.Manual) return;
            // Si el jugador atiende el mostrador, el primero de la cola es suyo: la plantilla sirve al siguiente.
            int index = PlayerServing ? 1 : 0;
            if (queue.Count > index && (index > 0 || queue[0].Arrived)) Serve(index);
        }

        /// <summary>El jugador está trabajando en el mostrador (lo marca el puesto).</summary>
        public bool PlayerServing { get; set; }

        /// <summary>Atiende al primero de la cola: se va con su vaso y el resto avanza.</summary>
        public void ServeFront() => Serve(0);

        private void Serve(int index)
        {
            if (queue.Count <= index) return;
            var c = queue[index];
            queue.RemoveAt(index);
            Served?.Invoke(c, c.HeadPosition);
            c.Leave(Pick(spawnPoints).position, true, Release);
            Reposition();
        }

        private void Reposition()
        {
            for (int i = 0; i < queue.Count; i++)
                queue[i].GoTo(queueSlots[i].position, i == 0 ? counterLookAt.position : queueSlots[i - 1].position);
        }

        private Customer Take()
        {
            Customer c;
            if (pool.Count > 0) { c = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1); }
            else c = Instantiate(prefab, transform);
            c.Dress(Pick(shirts), Pick(skins), Pick(hairs));
            return c;
        }

        private void Release(Customer c)
        {
            c.gameObject.SetActive(false);
            pool.Add(c);
        }

        private T Pick<T>(T[] items) => items[rng.Next(items.Length)];
    }
}

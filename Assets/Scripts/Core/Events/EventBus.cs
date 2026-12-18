using System;
using System.Collections.Generic;

namespace Lemons.Core.Events
{
    /// <summary>Bus de eventos tipado (§20.3). Sin estado global: cada partida tiene el suyo en su GameContext.</summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, List<Delegate>> handlers = new Dictionary<Type, List<Delegate>>();

        public void Subscribe<T>(Action<T> handler)
        {
            if (!handlers.TryGetValue(typeof(T), out var list)) handlers[typeof(T)] = list = new List<Delegate>();
            list.Add(handler);
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handlers.TryGetValue(typeof(T), out var list)) list.Remove(handler);
        }

        public void Publish<T>(T evt)
        {
            if (!handlers.TryGetValue(typeof(T), out var list)) return;
            // Copia: un suscriptor puede darse de baja mientras se reparte el evento.
            foreach (var h in list.ToArray()) ((Action<T>)h)(evt);
        }
    }

    /// <summary>Una venta: manual (minijuego) o automática (empleados).</summary>
    public readonly struct SaleEvent
    {
        public readonly string BusinessId;
        public readonly double Amount;
        public readonly bool Manual;
        public readonly Simulation.ManualQuality Quality;

        public SaleEvent(string businessId, double amount, bool manual, Simulation.ManualQuality quality)
        {
            BusinessId = businessId; Amount = amount; Manual = manual; Quality = quality;
        }
    }

    public readonly struct LevelBoughtEvent
    {
        public readonly string BusinessId;
        public readonly int Station;
        public readonly int NewLevel;
        public readonly double Cost;

        public LevelBoughtEvent(string businessId, int station, int newLevel, double cost)
        {
            BusinessId = businessId; Station = station; NewLevel = newLevel; Cost = cost;
        }
    }

    public readonly struct TutorialStepEvent
    {
        public readonly Tutorial.TutorialStep Step;
        public TutorialStepEvent(Tutorial.TutorialStep step) => Step = step;
    }
}

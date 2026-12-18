using UnityEngine;

namespace Lemons.Game.Npc
{
    /// <summary>Alguien que puede tener un bocadillo encima (Don Paco, el primo, el portavoz de la huelga).</summary>
    public interface ISpeaker
    {
        Vector3 HeadPosition { get; }
    }
}

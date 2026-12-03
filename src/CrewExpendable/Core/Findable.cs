using UnityEngine;

namespace CrewExpendable
{
    /// <summary>LethalLib hides the prefabs it makes, and copies inherit that, so the game's searches (saving the ship's
    /// items, clearing a moon...) miss them. This takes it off each copy; the prefab itself never wakes up.</summary>
    internal class Findable : MonoBehaviour
    {
        void Awake() { gameObject.hideFlags = HideFlags.None; }
    }
}

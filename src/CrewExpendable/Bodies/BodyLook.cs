using System.Collections.Generic;

namespace CrewExpendable
{
    /// <summary>What one body looks like: chosen by the host and sent to everyone.</summary>
    internal class BodyLook
    {
        public int Seed;
        public int Kind;        // place in the game's list of player bodies (StartOfRound.playerRagdolls)
        public string Suit;     // the suit's name (the list's order can differ between players)
        public string Tailor;   // a Suit Tailor share code, worn instead of Suit
        public List<string> Cosmetics; // MoreCompany cosmetic ids
        public int Flies;       // 0 fresh, 1 some, 2 a lot
        public float[] Pose;    // where each part of the body came to rest: 7 numbers each (position, rotation), inside the item

        public BodyLook WithoutPose() { var l = (BodyLook)MemberwiseClone(); l.Pose = null; return l; }
    }
}

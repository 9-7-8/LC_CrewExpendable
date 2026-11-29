namespace CrewExpendable
{
    /// <summary>With Remnants installed too, whose bodies or gear are used.</summary>
    internal enum From { Both, CrewExpendable, Remnants }

    /// <summary>With Mirage installed too, who decides how a raised body looks.</summary>
    internal enum LookFrom { Mirage, CrewExpendable }

    /// <summary>What goes where when Remnants is installed too. No game objects, so it can be tested outside the game
    /// (tools/table-test).</summary>
    internal class Parts
    {
        public readonly bool OurBodies, OurGear, TheirBodies, TheirGear;

        public Parts(bool remnants, From bodies, From gear)
        {
            OurBodies = !remnants || bodies != From.Remnants;
            OurGear = !remnants || gear != From.Remnants;
            TheirBodies = remnants && bodies != From.CrewExpendable;
            TheirGear = remnants && gear != From.CrewExpendable;
        }

        /// <summary>Remnants only puts bodies by its own gear. With its gear off, its bodies go in our places instead.</summary>
        public bool WePlaceTheirs => TheirBodies && !TheirGear;

        /// <summary>Remnants has placed its own bodies, and they're the only ones, so they get our gear too.</summary>
        public bool GearByTheirs => TheirBodies && TheirGear && !OurBodies && OurGear;

        /// <summary>Is there anything to put in our places? (Not when every body is one Remnants placed itself.)</summary>
        public bool UsePlaces => OurBodies || WePlaceTheirs;

        /// <summary>Whose body goes in one of our places. If it could be either, half are each. roll: 0 to 1.</summary>
        public bool TheirsHere(double roll) => WePlaceTheirs && (!OurBodies || roll < 0.5);
    }
}

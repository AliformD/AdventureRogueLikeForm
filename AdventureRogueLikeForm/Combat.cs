using System;
using System.Collections.Generic;
using System.Text;

namespace AdventureRogueLikeForm
{
    public class Combat
    {
        enum CombatPhase
        {
            PreCombat,
            PrePhase1,
            Phase1,
            PrePhase2,
            Phase2,
            EndofTurn, 
            EndOfCombat

        }
        int TurnCounter { get; set; }






    }
}

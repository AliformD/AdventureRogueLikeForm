using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AdventureRogueLike
{
    internal class inventory
    {
        // need to make bags and items dont forget these stats for bag slots

        public bool BagisFull { get; set; }
        public int BagSize { get; set; }
        public int emptyBagSize { get; set; }
    }
}

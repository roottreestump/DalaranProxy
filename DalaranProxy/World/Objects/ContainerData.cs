using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DalaranProxy.World.Objects
{
    public class ContainerData
    {
        public WowGuid128[] Slots = new WowGuid128[DalaranProxy.World.Enums.ItemConst.MaxBagSize];
        public uint? NumSlots;
    }
}

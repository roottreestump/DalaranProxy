using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DalaranProxy.World.Objects
{
    public class ObjectData
    {
        public WowGuid128 Guid;
        public int? EntryID;
        public uint? TypeID;
        public uint? DynamicFlags;
        public float? Scale;
    }
}

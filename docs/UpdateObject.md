# Update object demistified

Update object is one of the more complex opcodes used in 3.4.3 based server. Aim of this
is to help step by step provide information on how this update object is constructed.

### Target scenario

While I will try to provide complete information, the starting scenario that I will try to demisify
first is ActivePlayer update, containing only simple inv item slot. For this, relevant code pieces
from Cyphercore will be used (big thanks).

Entry point is `ActivePlayerData` from `UpdateFields.cs`.
From first look, class is using `UpdateField`, `UpdateFieldArray`, `DynamicUpdateField` properties
to define its members. 

Let's take a look at InvSlots:
```csharp
public UpdateFieldArray<ObjectGuid> InvSlots = new(141, 124, 125);
```
This is probably where items slots reside. We will come back to this later, as I would like to see
how class is serialized and how UpdateObject is constructed.

This seems like a good place to start:
```csharp
public void WriteUpdate(WorldPacket data, UpdateMask changesMask, bool ignoreNestedChangesMask, Player owner, Player receiver)
```

This is a huge method that contains all checks and dynamically constructs object. Let's take a peek
where `InvSlot` are used:
```csharp
if (changesMask[124])
        {
            for (int i = 0; i < 141; ++i)
            {
                if (changesMask[125 + i])
                {
                    data.WritePackedGuid(InvSlots[i]);
                }
            }
        }
```

We see that in the end, we are writing packed GUIDs. There are some checks for `changesMask` and when
these checks pass, the specific GUID is written. It seems like `changeMask` is not being changed
inside of this function, only being read. At the start of the function, there is this part of code:
```csharp
for (uint i = 0; i < 1; ++i)
    data.WriteUInt32(changesMask.GetBlocksMask(i));
data.WriteBits(changesMask.GetBlocksMask(1), 16);
for (uint i = 0; i < 48; ++i)
    if (changesMask.GetBlock(i) != 0)
        data.WriteBits(changesMask.GetBlock(i), 32);

```

This first for-loop kinda does not make sense, we can just re-write it as
```csharp
data.WriteUInt32(changesMask.GetBlocksMask(0));
data.WriteBits(changesMask.GetBlocksMask(1), 16);
```

Okay, so at the beginning, we write some kind of blockMask, being split into 4 bytes and 2 bytes,
a.k.a. uint32 and uin16 respectivly.

After this part, we are iterating 48 times, and each time, we checking if current block is not 0,
we write its value as 32 bits/4 bytes.

Since we are iterating 48 times, I would assume active player as 48 possible blocks of change.
Each block has 32 bits, so maximum of 48*32=1536 maximum bits written, or 192 bytes.


The end of function is nothing special, it's only flushing any leftover bits.
I think this is enough for now, we will check function params as needed.

Next this to figure out how these bits are set when some item in inventory is pushed. Possibly see how
`UpdateFieldArray` works under the hood.

Seems like this class does not have any special function for setting inventory slot, so whole logic
is probably executed when some inv slot is set.

`Player.cs` contains one reference to this member:
```csharp
public void SetInvSlot(int slot, ObjectGuid guid) { SetUpdateFieldValue(ref m_values.ModifyValue(m_activePlayerData).ModifyValue(m_activePlayerData.InvSlots, slot), guid); }
```

Seems like this is calling some nested values. Outer layer is a call to `SetUpdateFieldValue`:
```csharp
 SetUpdateFieldValue(<nested reference>, guid); 
```

Let's see what `SetUpdateFieldValue` does:
```csharp
public void SetUpdateFieldValue<T>(ref T value, T newValue) where T : new()
{
    if (!newValue.Equals(value))
    {
        value = newValue;
        AddToObjectUpdateIfNeeded();
    }
}
```

`AddToObjectUpdateIfNeeded` seems just to schedule object to be updates, not doing any
specific inv slots.

Seems like a dead end for now. Let's see where `WriteUpdate` is invoked:
```csharp
  public void WriteUpdate(WorldPacket data, UpdateFieldFlag fieldVisibilityFlags, Player owner, Player receiver)
        {
            WriteUpdate(data, _changesMask, false, owner, receiver);
        }

        public void WriteUpdate(WorldPacket data, UpdateMask changesMask, bool ignoreNestedChangesMask, Player owner, Player receiver)
        {
            for (uint i = 0; i < 1; ++i)
                data.WriteUInt32(changesMask.GetBlocksMask(i));
        ...
```

Oh, this is just probably a wrapper to make function compatible. But we see `_changeMask` here.
This is a member from `HasChangesMask` parent class.

While browsing code, seems like I found where change mask is being set.

Returning to original invocation of `SetUpdateFieldValue`, we are using this as first param:
```csharp
ref m_values.ModifyValue(m_activePlayerData).ModifyValue(m_activePlayerData.InvSlots, slot)
```

m_values is a member of `WorldObject` class and instance of `UpdateFieldHolder`.
This is what `ModifyValue` does:
```csharp
   public HasChangesMask ModifyValue(HasChangesMask updateData)
        {
            _changesMask.Set(updateData.Bit);
            return updateData;
        }
```

So param is `HasChangesMask` and also returns `HasChangesMask`. From what I see, return
value is only returned as convenience to chain invocations. Second part `ModifyValue(m_activePlayerData.InvSlots, slot)`
is a bit more interesting:
```csharp
 public ref U ModifyValue<U>(UpdateFieldArray<U> updateField, int index) where U : new()
        {
            MarkChanged(updateField, index);
            return ref updateField._values[index];
        }
```

This method accepts `UpdateFieldArray` with index. We are marking change and returning
indexed value. 

This is `MarkChanged`:
```csharp
public void MarkChanged<U>(UpdateFieldArray<U> updateField, int index) where U : new()
{
    _changesMask.Set(updateField.Bit);
    _changesMask.Set(updateField.FirstElementBit + index);
}
```

Bingo.


15.12.2025.

We will also compare values from wowpacketparser for 343:
```csharp
        [HasSniffData] // in ReadCreateObjectBlock
        [Parser(Opcode.SMSG_UPDATE_OBJECT, ClientVersionBuild.V3_4_4_59817)]
        public static void HandleUpdateObject(Packet packet)
```

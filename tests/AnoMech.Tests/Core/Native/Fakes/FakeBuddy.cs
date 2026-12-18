namespace AnoMech.Tests;

// The client's UIState.Buddy as ActorControlSelf 257 and 260 leave it (retail's handler, from the
// client's disassembly): 257 with p5 = 1 names p3 as p1's pet in the party list, and as the client's
// own pet when p4 is set; 260 sets the own pet's row (the action gates' DataId), order, stance and
// sic, whatever actor either arrives on.
internal sealed class FakeBuddy
{
    private const uint NoTarget = 0xE0000000;

    public uint PetEntityId { get; private set; } = NoTarget;
    public byte PetRow { get; private set; }
    public byte Order { get; private set; }
    public byte Stance { get; private set; }
    public byte Sic { get; private set; }
    public bool ZoneIn { get; private set; }
    // PartyMember.PetEntityId, by owner.
    public Dictionary<uint, uint> MemberPets { get; } = [];

    // Dalamud's IBuddyList.PetBuddy: there while the own pet's entity is a real one.
    public bool HasPetBuddy => PetEntityId is not (0 or NoTarget);

    public void SetBuddy(uint owner, uint row, uint pet, uint mine, uint kind)
    {
        if (kind != 1) return;
        MemberPets[owner] = pet;
        if (mine != 0) PetEntityId = pet;
    }

    public void SetPetInfo(uint row, uint order, uint stance, uint sic, uint flag)
    {
        PetRow = (byte)row;
        Order = (byte)order;
        Stance = (byte)stance;
        Sic = (byte)sic;
        ZoneIn = flag != 0;
    }
}

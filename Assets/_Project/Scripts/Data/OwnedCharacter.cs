namespace DesertFighters.Data
{
    /// <summary>One character the player owns. Several can share a character id, so they are told apart by instance id.</summary>
    public sealed class OwnedCharacter
    {
        public int InstanceId { get; set; }

        public string CharacterId { get; set; }

        public OwnedCharacter()
        {
        }

        public OwnedCharacter(int instanceId, string characterId)
        {
            InstanceId = instanceId;
            CharacterId = characterId;
        }
    }
}

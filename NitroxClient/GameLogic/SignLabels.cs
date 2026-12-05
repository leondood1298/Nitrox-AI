using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace NitroxClient.GameLogic;

public class SignLabels(Entities entities)
{
    private readonly Entities entities = entities;

    public void BroadcastState(uGUI_SignInput sign)
    {
        PrefabIdentifier parentIdentifier = sign.gameObject.FindAncestor<PrefabIdentifier>();
        if (!parentIdentifier || !parentIdentifier.TryGetIdOrWarn(out NitroxId id))
        {
            return;
        }
        EntitySignMetadata metadata = new(sign.text, sign.colorIndex, sign.scaleIndex, sign.elementsState, sign.IsBackground());
        entities.BroadcastMetadataUpdate(id, metadata);
    }
}

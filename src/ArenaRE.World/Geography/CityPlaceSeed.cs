namespace ArenaRE;

/// <summary>Packed city place-record seed pair identifying a building's shop seed and shopkeeper NPC seed.</summary>
/// <param name="EncodedSquare">16-bit packed building square word (<c>(tileY &lt;&lt; 8) | tileX</c>).</param>
/// <param name="PlaceRecordWord">Full 32-bit city place-list record word used as the shopkeeper name seed.</param>
public readonly record struct CityPlaceSeed(ushort EncodedSquare, uint PlaceRecordWord);

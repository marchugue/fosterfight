using Godot;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Collection of command combos assigned to a fighter or shared globally.
	/// </summary>
	[GlobalClass]
	public partial class ComboMoveSet : Resource
	{
		[Export] public Godot.Collections.Array<ComboMoveData> Moves { get; set; } = new();
	}
}

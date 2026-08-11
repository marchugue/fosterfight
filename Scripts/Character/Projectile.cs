using Godot;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// A travelling hitbox that moves horizontally, checks for overlap with
	/// the opponent's hurtbox, deals damage on contact, and self-destructs.
	///
	/// Spawned by CharacterController when a command move with a ProjectileScene
	/// begins its Active phase. The projectile carries all the attack data
	/// from the move that created it and fires the same AttackHit signal
	/// chain back to the spawning controller.
	/// </summary>
	public partial class Projectile : Area2D
	{
		/// <summary>Horizontal speed in pixels/second.</summary>
		[Export] public float Speed { get; set; } = 600f;

		/// <summary>Max distance before self-destruct (prevents runaway projectiles).</summary>
		[Export] public float MaxDistance { get; set; } = 1400f;

		// Set by the spawner (CharacterController) before the first frame.
		public int Direction { get; set; } = 1;
		public AttackData? AttackStats { get; set; }
		public Area2D? TargetHurtbox { get; set; }
		public new CharacterController? Owner { get; set; }

		private float _distanceTravelled;
		private bool _hasHit;

		public override void _PhysicsProcess(double delta)
		{
			if (_hasHit)
			{
				return;
			}

			float step = Speed * (float)delta * Direction;
			var pos = GlobalPosition;
			pos.X += step;
			GlobalPosition = pos;
			_distanceTravelled += Mathf.Abs(step);

			// Self-destruct if off-screen or max range.
			if (_distanceTravelled >= MaxDistance ||
				pos.X < Constants.Stage.WorldMinX - 100f ||
				pos.X > Constants.Stage.WorldMaxX + 100f)
			{
				QueueFree();
				return;
			}

			// Check hit against opponent hurtbox.
			if (TargetHurtbox is not null && AttackStats is not null && OverlapsArea(TargetHurtbox))
			{
				_hasHit = true;
				Owner?.OnProjectileHit(this);
				// Brief flash before despawn.
				var timer = GetTree().CreateTimer(0.05);
				timer.Timeout += QueueFree;
			}
		}
	}
}

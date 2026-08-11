using Godot;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Spawns fading sprite afterimages while the fighter is dashing to sell speed.
	/// </summary>
	public partial class DashTrail : Node
	{
		[Export] public NodePath SpritePath { get; set; } = "../Sprite";
		[Export] public NodePath MovementPath { get; set; } = "../CharacterMovement";

		private AnimatedSprite2D? _sprite;
		private CharacterMovement? _movement;
		private float _spawnTimer;
		private float _trailActiveRemaining;

		public override void _Ready()
		{
			_sprite = GetNodeOrNull<AnimatedSprite2D>(SpritePath);
			_movement = GetNodeOrNull<CharacterMovement>(MovementPath);

			if (_movement is not null)
			{
				_movement.DashStarted += _ =>
				{
					_spawnTimer = 0f;
					_trailActiveRemaining = Constants.Movement.DashDurationSeconds + Constants.Movement.DashTrailPostSeconds;
					SpawnGhost();
				};
				_movement.DashEnded += () =>
					_trailActiveRemaining = Constants.Movement.DashTrailPostSeconds;
			}
		}

		public override void _Process(double delta)
		{
			if (_sprite is null || _movement is null)
			{
				return;
			}

			float dt = (float)delta;
			if (_trailActiveRemaining > 0f)
			{
				_trailActiveRemaining -= dt;
			}

			bool spawning = _movement.IsDashing || _trailActiveRemaining > 0f;
			if (!spawning)
			{
				return;
			}

			_spawnTimer -= dt;
			if (_spawnTimer > 0f)
			{
				return;
			}

			_spawnTimer = Constants.Movement.DashTrailSpawnInterval;
			SpawnGhost();
		}

		private void SpawnGhost()
		{
			if (_sprite?.SpriteFrames is null)
			{
				return;
			}

			string animation = _sprite.Animation;
			if (!_sprite.SpriteFrames.HasAnimation(animation))
			{
				return;
			}

			var texture = _sprite.SpriteFrames.GetFrameTexture(animation, _sprite.Frame);
			if (texture is null)
			{
				return;
			}

			var ghost = new Sprite2D
			{
				Texture = texture,
				FlipH = _sprite.FlipH,
				Scale = _sprite.Scale * 1.06f,
				Modulate = new Color(0.45f, 0.92f, 1f, Constants.Movement.DashTrailStartAlpha),
				ZIndex = _sprite.ZIndex - 1
			};
			Node spawnParent = GetParent()?.GetParent() ?? GetTree().CurrentScene;
			spawnParent.AddChild(ghost);
			ghost.GlobalTransform = _sprite.GlobalTransform;

			var tween = ghost.CreateTween();
			tween.SetParallel(true);
			tween.TweenProperty(ghost, "modulate:a", 0f, Constants.Movement.DashTrailFadeSeconds)
				.SetTrans(Tween.TransitionType.Quad)
				.SetEase(Tween.EaseType.Out);
			tween.TweenProperty(ghost, "modulate", new Color(0.2f, 0.55f, 1f, 0f), Constants.Movement.DashTrailFadeSeconds)
				.SetTrans(Tween.TransitionType.Quad)
				.SetEase(Tween.EaseType.Out);
			tween.TweenProperty(ghost, "scale", ghost.Scale * 0.88f, Constants.Movement.DashTrailFadeSeconds)
				.SetTrans(Tween.TransitionType.Quad)
				.SetEase(Tween.EaseType.Out);
			tween.Chain().TweenCallback(Callable.From(ghost.QueueFree));
		}
	}
}

using Godot;
using FosterFight.Utilities;

namespace FosterFight.UI
{
	/// <summary>
	/// Controller for the reusable Scenes/Components/HealthBar.tscn.
	///
	/// Visual layers, back to front:
	///   Border    - TextureRect. The custom border + "empty" bar art.
	///               Full size, never moves, never touched by this script.
	///               Wherever the fill has depleted, this is what shows
	///               through underneath.
	///   DelayClip - Control with Clip Contents = ON. Window onto DelayBar.
	///     DelayBar - TextureRect, your custom art in its "delay" color/
	///               style. Same shape as Bar, different texture — swap
	///               art, not code. Always kept at full width; only
	///               DelayClip's Size.X is animated.
	///   BarClip   - Control with Clip Contents = ON. Window onto Bar.
	///     Bar     - TextureRect, your custom art in its normal fill
	///               color/style. Always kept at full (max-health) width
	///               and never resized, so the art is never stretched.
	///               Only BarClip's Size.X shrinks/grows, which reads as
	///               the bar "shifting"/retracting with damage.
	///
	/// DelayClip sits above Border but below BarClip in the tree, so
	/// Bar always draws on top and DelayBar only peeks out in the gap
	/// where it's currently wider than Bar.
	///
	/// Editor setup notes:
	///   - BarClip and DelayClip must both be authored at the SAME full
	///     rect (position + size) — the max-health state. This script
	///     caches BarClip's width once in _Ready() as the shared
	///     reference for both.
	///   - Give BarClip and DelayClip a Top-Left anchor preset (not Full
	///     Rect), so setting Size.X directly in code isn't fought by
	///     anchoring.
	///   - Bar and DelayBar should also be Top-Left, positioned at (0,0)
	///     relative to their own clip parent.
	///   - This assumes the bar depletes from the RIGHT with the left
	///     edge fixed (the usual Player 1 layout). For a mirrored
	///     Player 2 bar, scaling the whole component -1 on X in the HUD
	///     scene is simpler and less error-prone than adding a direction
	///     branch to this script.
	///   - Set Constants.UI.HealthDelayHoldSeconds to 1 to match "hold
	///     for 1 second before draining" — this script doesn't hardcode
	///     that number so it stays tunable in one place.
	/// </summary>
	public partial class HealthBarComponent : Control
	{
		[Export] public NodePath BarClipPath { get; set; } = "%BarClip";
		[Export] public NodePath BarPath { get; set; } = "%Bar";
		[Export] public NodePath DelayClipPath { get; set; } = "%DelayClip";
		[Export] public NodePath DelayBarPath { get; set; } = "%DelayBar";
		[Export] public NodePath NameLabelPath { get; set; } = "%NameLabel";
		[Export] public NodePath RoundIndicator1Path { get; set; } = "%RoundIndicator1";
		[Export] public NodePath RoundIndicator2Path { get; set; } = "%RoundIndicator2";

		[Export] public Texture2D? WinTexture { get; set; }
		[Export] public Texture2D? OffTexture { get; set; }

		private Control _barClip = null!;
		private TextureRect _bar = null!;
		private Control _delayClip = null!;
		private TextureRect _delayBar = null!;
		private Label _nameLabel = null!;
		private TextureRect? _roundIndicator1;
		private TextureRect? _roundIndicator2;

		private float _maxWidth;
		private float _max = 1f;
		private float _lastKnownCurrent = -1f;
		private Tween? _delayTween;
		private int _roundsWon;

		public override void _Ready()
		{
			_barClip = GetNode<Control>(BarClipPath);
			_bar = GetNode<TextureRect>(BarPath);
			_delayClip = GetNode<Control>(DelayClipPath);
			_delayBar = GetNode<TextureRect>(DelayBarPath);
			_nameLabel = GetNode<Label>(NameLabelPath);

			_roundIndicator1 = GetNodeOrNull<TextureRect>(RoundIndicator1Path);
			_roundIndicator2 = GetNodeOrNull<TextureRect>(RoundIndicator2Path);

			// BarClip's authored width IS the max-health width — cache it
			// once so all the percentage math below has a stable reference,
			// for both BarClip and DelayClip.
			_maxWidth = _barClip.Size.X;

			// Lock both bar textures to full width so neither is ever
			// stretched; only their clip windows will ever change.
			_bar.Size = new Vector2(_maxWidth, _bar.Size.Y);
			_bar.Position = new Vector2(0f, _bar.Position.Y);
			_delayBar.Size = new Vector2(_maxWidth, _delayBar.Size.Y);
			_delayBar.Position = new Vector2(0f, _delayBar.Position.Y);

			UpdateIndicatorVisuals();
		}

		public void SetHealth(float current, float max)
		{
			_max = Mathf.Max(max, 0.0001f);
			float clampedCurrent = Mathf.Clamp(current, 0f, _max);
			bool tookDamage = _lastKnownCurrent >= 0f && clampedCurrent < _lastKnownCurrent;

			// Main bar always reflects current health instantly — no tween.
			// This just resizes the clip window; Bar's texture is untouched.
			_barClip.Size = new Vector2(WidthForValue(clampedCurrent), _barClip.Size.Y);

			_delayTween?.Kill();

			if (tookDamage)
			{
				// Hold the delay clip at (at least) the pre-hit width...
				float holdWidth = Mathf.Max(_delayClip.Size.X, WidthForValue(_lastKnownCurrent));
				_delayClip.Size = new Vector2(holdWidth, _delayClip.Size.Y);

				// ...then, if a full second passes with no further damage,
				// drain it down to match the new current width. Any new
				// hit within that second kills this tween above and
				// restarts the hold, so the drain only ever begins once
				// the player has genuinely stopped taking damage.
				_delayTween = CreateTween();
				_delayTween.TweenInterval(Constants.UI.HealthDelayHoldSeconds);
				_delayTween.TweenProperty(_delayClip, "size:x", WidthForValue(clampedCurrent), Constants.UI.HealthDelayDrainSeconds)
					.SetTrans(Tween.TransitionType.Sine)
					.SetEase(Tween.EaseType.Out);
			}
			else
			{
				// Healing or a round reset — no trailing indicator needed,
				// snap both bars together immediately.
				_delayClip.Size = new Vector2(WidthForValue(clampedCurrent), _delayClip.Size.Y);
			}

			_lastKnownCurrent = clampedCurrent;
		}

		public void SetFighterName(string fighterName)
		{
			_nameLabel.Text = fighterName;
		}

		public void SetRoundWins(int wins)
		{
			_roundsWon = Mathf.Max(wins, 0);
			UpdateIndicatorVisuals();
		}

		public void SetIndicatorTextures(Texture2D winTexture, Texture2D? offTexture = null)
		{
			WinTexture = winTexture;
			OffTexture = offTexture;
			UpdateIndicatorVisuals();
		}

		private void UpdateIndicatorVisuals()
		{
			UpdateSingleIndicator(_roundIndicator1, isWon: _roundsWon >= 1);
			UpdateSingleIndicator(_roundIndicator2, isWon: _roundsWon >= 2);
		}

		private void UpdateSingleIndicator(TextureRect? indicator, bool isWon)
		{
			if (indicator is null) return;

			if (isWon)
			{
				if (WinTexture is not null)
				{
					indicator.Texture = WinTexture;
				}
				indicator.Modulate = Colors.White;
			}
			else
			{
				if (OffTexture is not null)
				{
					indicator.Texture = OffTexture;
					indicator.Modulate = Colors.White;
				}
				else
				{
					if (WinTexture is not null)
					{
						indicator.Texture = WinTexture;
					}
					indicator.Modulate = new Color(0.25f, 0.25f, 0.25f, 0.4f);
				}
			}
		}

		private float WidthForValue(float value) => _maxWidth * (value / _max);
	}
}

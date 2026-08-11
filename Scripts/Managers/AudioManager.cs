using System.Collections.Generic;
using Godot;

namespace FosterFight.Managers
{
	/// <summary>
	/// Autoload singleton that owns music and sound-effect playback. Keeps a
	/// small pool of SFX players so overlapping sounds (e.g. two hits in the
	/// same frame) don't cut each other off, and a single dedicated player
	/// for looping background music with crossfade-free track switching.
	/// </summary>
	public partial class AudioManager : Node
	{
		public static AudioManager Instance { get; private set; } = null!;

		private const int SfxPoolSize = 8;

		/// <summary>
		/// Assign this in the Godot editor (AutoLoad node inspector) to the track
		/// you want to play on the character-select and menu screens.
		/// </summary>
		[Export] public AudioStream? SelectScreenBgm { get; set; }
		[Export] public AudioStream? BattleBgm { get; set; }

		[Export] public AudioStream? RoundIntroSfx { get; set; }
		[Export] public AudioStream? FightCallSfx { get; set; }
		[Export] public AudioStream? KoSfx { get; set; }
		[Export] public AudioStream? MatchWinSfx { get; set; }
		[Export] public AudioStream? SelectCharacterVoiceSfx { get; set; }

		private AudioStreamPlayer _musicPlayer = null!;
		private readonly List<AudioStreamPlayer> _sfxPool = new();
		private int _nextSfxPlayer = 0;
		private Tween? _bgmTween;

		public override void _Ready()
		{
			Instance = this;

			_musicPlayer = new AudioStreamPlayer { Name = "MusicPlayer", Bus = "Master" };
			AddChild(_musicPlayer);

			for (int i = 0; i < SfxPoolSize; i++)
			{
				var player = new AudioStreamPlayer { Name = $"SfxPlayer{i}", Bus = "Master" };
				AddChild(player);
				_sfxPool.Add(player);
			}

			// Automatically load default audio clips if not explicitly assigned in the Inspector
			SelectScreenBgm ??= LoadAudioFallback("res://Assets/Audio/BGM/menu.mp3", "res://Assets/Audio/BGM/menu.wav", "res://Assets/Audio/SFX/ddlc-select-sfx.mp3");
			BattleBgm ??= LoadAudioFallback("res://Assets/Audio/BGM/battle.mp3", "res://Assets/Audio/BGM/battle.wav", "res://Assets/Audio/BGM/cps2-guile-stage.mp3");
			RoundIntroSfx ??= LoadAudioFallback("res://Assets/Audio/SFX/round_intro.mp3", "res://Assets/Audio/SFX/round_intro.wav", "res://Assets/Audio/SFX/appear-select.mp3");
			FightCallSfx ??= LoadAudioFallback("res://Assets/Audio/SFX/fight.mp3", "res://Assets/Audio/SFX/fight.wav", "res://Assets/Audio/SFX/select.mp3");
			KoSfx ??= LoadAudioFallback("res://Assets/Audio/SFX/ko.mp3", "res://Assets/Audio/SFX/ko.wav", "res://Assets/Audio/SFX/hover.mp3");
			MatchWinSfx ??= SelectScreenBgm;
			SelectCharacterVoiceSfx ??= LoadAudioFallback("res://Assets/Audio/SFX/choose_character.mp3", "res://Assets/Audio/SFX/choose_character.wav", "res://Assets/Audio/SFX/appear-select.mp3");

			ApplyVolumes();

			var gm = GetNodeOrNull<GameManager>("/root/GameManager");
			if (gm is not null)
			{
				gm.SettingsChanged += ApplyVolumes;
			}
		}

		private static AudioStream? LoadAudioFallback(params string[] candidatePaths)
		{
			foreach (var path in candidatePaths)
			{
				if (ResourceLoader.Exists(path))
				{
					return GD.Load<AudioStream>(path);
				}
			}
			return null;
		}

		public void PlayMusic(AudioStream track, bool loop = true)
		{
			_bgmTween?.Kill();
			if (_musicPlayer.Stream == track && _musicPlayer.Playing)
			{
				_musicPlayer.VolumeDb = GetTargetMusicDb();
				return;
			}

			_musicPlayer.Stream = track;
			_musicPlayer.VolumeDb = GetTargetMusicDb();
			_musicPlayer.Play();
		}

		public void FadeInMusic(AudioStream track, float durationSeconds = 1.5f)
		{
			_bgmTween?.Kill();
			float targetDb = GetTargetMusicDb();

			if (_musicPlayer.Stream != track || !_musicPlayer.Playing)
			{
				_musicPlayer.Stream = track;
				_musicPlayer.VolumeDb = -60f;
				_musicPlayer.Play();
			}

			_bgmTween = CreateTween();
			_bgmTween.TweenProperty(_musicPlayer, "volume_db", targetDb, durationSeconds)
				.SetTrans(Tween.TransitionType.Linear)
				.SetEase(Tween.EaseType.Out);
		}

		public void FadeOutMusic(float durationSeconds = 1.5f)
		{
			if (!_musicPlayer.Playing)
			{
				return;
			}

			_bgmTween?.Kill();
			_bgmTween = CreateTween();
			_bgmTween.TweenProperty(_musicPlayer, "volume_db", -60f, durationSeconds)
				.SetTrans(Tween.TransitionType.Linear)
				.SetEase(Tween.EaseType.In);
			_bgmTween.TweenCallback(Callable.From(StopMusic));
		}

		public void StopMusic()
		{
			_bgmTween?.Kill();
			_musicPlayer.Stop();
		}

		/// <summary>True while the background music player is running.</summary>
		public bool IsMusicPlaying => _musicPlayer.Playing;

		public void PlayRoundIntroSfx()
		{
			if (RoundIntroSfx is not null) PlaySfx(RoundIntroSfx);
		}

		public void PlayFightSfx()
		{
			if (FightCallSfx is not null) PlaySfx(FightCallSfx);
		}

		public void PlayKoSfx()
		{
			if (KoSfx is not null) PlaySfx(KoSfx);
		}

		public void PlayMatchWinSfx()
		{
			PlayMenuMusic();
		}

		public void PlaySelectCharacterVoiceSfx()
		{
			if (SelectCharacterVoiceSfx is not null) PlaySfx(SelectCharacterVoiceSfx);
		}

		public void PlayMenuMusic()
		{
			if (SelectScreenBgm is not null)
			{
				if (!_musicPlayer.Playing || _musicPlayer.Stream != SelectScreenBgm)
				{
					PlayMusic(SelectScreenBgm);
				}
			}
		}

		public void PlaySfx(AudioStream clip)
		{
			var player = _sfxPool[_nextSfxPlayer];
			_nextSfxPlayer = (_nextSfxPlayer + 1) % _sfxPool.Count;
			player.Stream = clip;
			player.PitchScale = 1.0f;
			player.Play();
		}

		/// <summary>
		/// Like <see cref="PlaySfx"/> but with a custom pitch scale.
		/// Use this to differentiate sounds for Player 1 vs Player 2.
		/// </summary>
		public void PlaySfxPitched(AudioStream clip, float pitchScale)
		{
			var player = _sfxPool[_nextSfxPlayer];
			_nextSfxPlayer = (_nextSfxPlayer + 1) % _sfxPool.Count;
			player.Stream = clip;
			player.PitchScale = Mathf.Max(0.01f, pitchScale);
			player.Play();
		}

		private float GetTargetMusicDb()
		{
			var gm = GetNodeOrNull<GameManager>("/root/GameManager");
			float master = gm?.Settings.MasterVolume ?? 1.0f;
			float music = gm?.Settings.MusicVolume ?? 0.8f;
			return LinearToDb(master * music);
		}

		private void ApplyVolumes()
		{
			_musicPlayer.VolumeDb = GetTargetMusicDb();
			var gm = GetNodeOrNull<GameManager>("/root/GameManager");
			float master = gm?.Settings.MasterVolume ?? 1.0f;
			float sfx = gm?.Settings.SfxVolume ?? 1.0f;

			foreach (var player in _sfxPool)
			{
				player.VolumeDb = LinearToDb(master * sfx);
			}
		}

		private static float LinearToDb(float linear) => Mathf.LinearToDb(Mathf.Max(linear, 0.0001f));
	}
}

using Godot;

namespace FosterFight.UI
{
	/// <summary>
	/// TextureButton with inspector-friendly normal, hover, and pressed textures,
	/// an optional text label rendered on top, and an optional scene-change action.
	///
	/// Text:  Set <see cref="ButtonText"/> in the inspector. A Label child is
	///        created at runtime and centered on the button.
	///
	/// Scene change:  Set <see cref="TargetScene"/> to a scene path (e.g.
	///        "res://Scenes/CharacterSelect.tscn") and the button will
	///        automatically change to that scene when pressed.  Leave empty
	///        to handle the press in code instead (via the Pressed signal).
	/// </summary>
	public partial class TexturedButtonComponent : TextureButton
	{
		[Export] public Texture2D? NormalTexture { get; set; }
		[Export] public Texture2D? HoverTexture { get; set; }
		[Export] public Texture2D? PressedTexture { get; set; }

		[ExportGroup("Label")]
		/// <summary>Text displayed centered on the button. Leave empty for no label.</summary>
		[Export] public string ButtonText { get; set; } = "";
		/// <summary>Font size for the label overlay.</summary>
		[Export] public int FontSize { get; set; } = 20;
		/// <summary>Font color for the label overlay.</summary>
		[Export] public Color FontColor { get; set; } = Colors.White;

		[ExportGroup("Navigation")]
		/// <summary>
		/// Scene path to change to when pressed (e.g. "res://Scenes/Battle.tscn").
		/// Leave empty to skip automatic navigation and handle Pressed manually.
		/// </summary>
		[Export(PropertyHint.File, "*.tscn")] public string TargetScene { get; set; } = "";

		public override void _Ready()
		{
			StretchMode = StretchModeEnum.KeepAspectCentered;
			IgnoreTextureSize = true;

			if (NormalTexture is not null)
			{
				TextureNormal = NormalTexture;
			}

			if (HoverTexture is not null)
			{
				TextureHover = HoverTexture;
			}

			if (PressedTexture is not null)
			{
				TexturePressed = PressedTexture;
			}

			// Create a centered text label on top of the button if text is set.
			if (!string.IsNullOrEmpty(ButtonText))
			{
				var label = new Label
				{
					Text = ButtonText,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
					MouseFilter = MouseFilterEnum.Ignore, // clicks pass through to button
				};
				label.AddThemeColorOverride("font_color", FontColor);
				label.AddThemeFontSizeOverride("font_size", FontSize);
				// Anchor label to fill the entire button area.
				label.SetAnchorsPreset(LayoutPreset.FullRect);
				AddChild(label);
			}

			// Auto-navigate to TargetScene on press if a path is set.
			if (!string.IsNullOrEmpty(TargetScene))
			{
				Pressed += () => GetTree().ChangeSceneToFile(TargetScene);
			}
		}
	}
}

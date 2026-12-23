using Godot;
using ProjectHelix.Core;

namespace ProjectHelix.UI;

/// <summary>
/// Clean post-apocalyptic Title Screen routing players into the Safe Zone shelter.
/// </summary>
public partial class TitleScreen : Control
{
    public override void _Ready()
    {
        Button continueBtn = GetNode<Button>("Center/Card/VBox/ContinueButton");
        Button newGameBtn = GetNode<Button>("Center/Card/VBox/NewGameButton");
        Button quitBtn = GetNode<Button>("Center/Card/VBox/QuitButton");

        bool hasSave = GameManager.Instance?.HasSavedState ?? false;
        continueBtn.Disabled = !hasSave;
        continueBtn.Pressed += () =>
        {
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://scenes/safe_zone.tscn");
        };

        newGameBtn.Pressed += () =>
        {
            if (GameManager.Instance is not null)
            {
                GameManager.Instance.Data.Backpack.Clear();
                GameManager.Instance.Data.Health = 100f;
                GameManager.Instance.SaveToDisk();
            }
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://scenes/safe_zone.tscn");
        };

        quitBtn.Pressed += () => GetTree().Quit();
    }
}

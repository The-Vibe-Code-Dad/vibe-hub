partial class Hub
{
    bool picking, waitForPickerRelease;

    // Keep the signal alive for Windows' nested modal loop, including overwrite
    // prompts. The Pad process can keep moving the cursor even if Hub is busy.
    T WithPicker<T>(Func<T> show)
    {
        if (picking) throw new IOException("Finish choosing a file or folder first.");
        EndTilePress();
        Env.Signal("HideBoard");
        using var signal = new EventWaitHandle(true, EventResetMode.ManualReset, Env.Name("FilePicker." + Environment.ProcessId));
        picking = true;
        try { return show(); }
        finally
        {
            signal.Reset();
            picking = false;
            waitForPickerRelease = true;
        }
    }
    string PickerTitle(string title)
    {
        var labels = PadLayout.Labels(controller.Family);
        return $"{title}    ·    Left stick moves    {labels[0]} clicks    {labels[1]} cancels    Right stick scrolls    {labels[2]} types";
    }
    bool Choose(FileDialog dialog)
    {
        var title = dialog.Title;
        if (string.IsNullOrEmpty(title)) title = dialog is SaveFileDialog ? "Save as" : "Open";
        dialog.Title = PickerTitle(title);
        dialog.RestoreDirectory = true;
        return WithPicker(() => dialog.ShowDialog(this) == DialogResult.OK);
    }
    bool Choose(FolderBrowserDialog dialog)
    {
        dialog.Description = PickerTitle(dialog.Description);
        return WithPicker(() => dialog.ShowDialog(this) == DialogResult.OK);
    }
    bool Choose(Microsoft.Win32.OpenFolderDialog dialog)
    {
        dialog.Title = PickerTitle(dialog.Title);
        return WithPicker(() => dialog.ShowDialog() == true);
    }

    // Keep the shell's folder history for media separate from games and saves.
    static OpenFileDialog MediaPicker(string op, bool wallpaper)
    {
        bool music = op == "music";
        var folder = Environment.GetFolderPath(music ? Environment.SpecialFolder.MyMusic : Environment.SpecialFolder.MyPictures);
        return new OpenFileDialog
        {
            Title = music ? "Choose a track" : op == "shots" ? "Add screenshots" : wallpaper ? "Choose a wallpaper" : "Choose a cover",
            InitialDirectory = folder,
            ClientGuid = music ? new("a2a46c4e-e54f-42c3-a9e1-45c98a22e84e") :
            wallpaper ? new("c00801bf-39b5-448f-bc08-0668bf18bf19") : new("befd2516-a703-4d60-b95d-4129ebee0148"),
            Filter = music ? "Audio|*.mp3;*.ogg;*.wav;*.m4a" : "Pictures|*.png;*.webp;*.jpg;*.jpeg;*.bmp;*.gif",
            Multiselect = op == "shots"
        };
    }
}

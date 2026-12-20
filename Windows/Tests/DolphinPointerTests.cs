static class DolphinPointerTests
{
    public static int Run()
    {
        if (!DolphinWindows.IsDolphin("dolphin") || DolphinWindows.IsDolphin("dolphin-other")) throw new Exception("Wrong process");
        var cases = new (string caption, bool modal, bool tracked, bool full, bool desktop)[]{
   ("Dolphin 2506a",false,false,false,true),
   ("Update available",false,false,false,true),
   ("Update available",false,true,false,true),
   ("Mise à jour disponible",true,true,false,true),
   ("Dolphin 2609b",false,false,false,true),
   ("Dolphin 5.0-21333",false,false,false,true),
   ("Dolphin 2506a",false,true,false,false),
   ("Dolphin 2506a",false,false,true,false),
   ("Dolphin 2506a | Game | 60 FPS",false,false,false,false),
   ("Dolphin",false,false,false,false),
   ("",false,false,false,false),
   ("Game",false,true,false,false)
  };
        foreach (var c in cases)
        {
            if (DolphinWindows.Desktop(c.caption, c.modal, c.tracked, c.full) != c.desktop)
                throw new Exception("Incorrect route for " + c.caption);
        }
        Console.WriteLine("PASS Dolphin update, manager, modal, fullscreen, tracked and render windows (" + cases.Length + " cases)");
        return 0;
    }
}

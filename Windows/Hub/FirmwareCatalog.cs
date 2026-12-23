// These describe one supported setup per console. Optional items never
// block play. An emulator may also support other revisions and regions.
static partial class FirmwareLibrary
{
    internal record Need(string names, string label = "", long size = 0, string digest = "", bool optional = false)
    {
        internal bool Key => names is "prod.keys" or "title.keys" or "aes_keys.txt";
        internal bool Accepts(string name) => name.Length > 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            !name.EndsWith('.') && !name.EndsWith(' ') &&
            names.Split('|').Any(pattern => System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(pattern, name, true));
    }
    record SystemFiles(string folder, string note, Need[] files);
    static Need Bios(string name, string md5, bool optional = false) => new(name, "BIOS", 0, md5, optional);
    static readonly SystemFiles[] Catalog = [
        new("PS3","RPCS3 · Install the update with File → Install Firmware.",
            [new("PS3UPDAT.PUP","Sony 4.93",206197916,"158471FD834F8EA8036136B6AAB43CD86C7BA73D79CA30E0AF3C0FE0001CF365")]),
        new("PS Vita","Vita3K · Install the system update and separate fonts using File → Install Firmware.",
            [new("PSVUPDAT.PUP","Sony 3.74",133834240,"6EF6DC8DA6DB026F28647713E473486D770087A605C52A8D751BFCA7478386CF"),
             new("PSP2UPDAT.PUP|PSP2UPDAT_FONT.PUP|font_fresh.pup","Fonts",56778752,"C3C03FC7363DD573D90E5157629BF11551F434B283CC898D9FFC71DD716B791C")]),
        new("Switch","Install the ZIP in your emulator’s firmware menu. Key files are checked by presence only.",
            [new("Firmware*.zip","System archive"),new("prod.keys","Keys"),new("title.keys","Title keys",optional:true)]),
        new("PS2","PCSX2 · Use a 4 MiB BIOS from your own console. Select it in BIOS settings.",
            [new("*.bin","PS2 BIOS",4194304)]),
        new("PS1","DuckStation or Beetle PSX · Use the BIOS for your game region. USA is shown first.",
            [Bios("scph5501.bin","490f666e1afb15b7362b406ed1cea246"),
             Bios("scph5500.bin","8dd7d5296a650fac7319bce665a6a53c",true),
             Bios("scph5502.bin","32736f17079d0b2b7024407c39bd3050",true)]),
        new("Xbox","xemu · Select the MCPX boot ROM, compatible flash ROM and a virtual hard disk.",
            [new("mcpx_1.0.bin","Boot ROM",512),new("bios*.bin|complex*.bin|flash*.bin","Flash ROM"),new("*.qcow2","Hard disk")]),
        new("Nintendo DS","melonDS DS · Optional for DS mode.",
            [Bios("bios7.bin","df692a80a5b1bc90728bc3dfc76cd948",true),Bios("bios9.bin","a392174eb3e572fed6447e956bde4b25",true),
             new("firmware.bin","Firmware",optional:true)]),
        new("Nintendo DSi","melonDS DS · Keep all four files from the same DSi together.",
            [new("dsi_bios7.bin"),new("dsi_bios9.bin"),new("dsi_firmware.bin"),new("dsi_nand.bin")]),
        new("Nintendo 3DS","Citra · Optional system file. Only its presence is checked.",[new("aes_keys.txt","Keys",optional:true)]),
        new("Nintendo 64DD","n64emu · Disk drive startup ROM.",[new("IPL.n64|64DD_IPL.bin","IPL")]),
        new("GameCube","Dolphin · Optional startup ROM. Match the game region.",[new("IPL.bin","Boot ROM",optional:true)]),
        new("Wii","Dolphin · Optional personal system backup for the Wii Menu.",[new("nand.bin","NAND",optional:true)]),
        new("Game Boy","Gambatte · Optional for the original boot screen.",[Bios("gb_bios.bin","32fbbd84168d3482956eb3c5051637f5",true)]),
        new("Game Boy Color","Gambatte · Optional for the original boot screen.",[Bios("gbc_bios.bin","dbfce9db9deaa2567f6a84fde55f9680",true)]),
        new("Game Boy Advance","mGBA · Optional for the original boot screen.",[Bios("gba_bios.bin","a860e8c0b6d573d191e4ec7db1b1e4f6",true)]),
        new("Famicom Disk System","Nestopia · For FDS games.",[Bios("disksys.rom","ca30b50f880eb660a320674ed365ef7a")]),
        new("Dreamcast","Flycast · Optional boot ROM in the dc system folder.",[Bios("dc_boot.bin","e10c53c2f8b90bab96ead2d368858623",true)]),
        new("Sega CD","PicoDrive · USA, Europe and Japan respectively. Match the disc region.",
            [Bios("bios_CD_U.bin","2efd74e3232ff260e371b99f84024f7f"),new("bios_CD_E.bin",optional:true),new("bios_CD_J.bin",optional:true)]),
        new("Saturn","Beetle Saturn · Use MPR for USA or Europe and Sega 101 for Japan.",
            [Bios("mpr-17933.bin","3240872c70984b6cbfda1586cab68dbe"),Bios("sega_101.bin","85ec9ca47d8f6807718151cbcca8b964",true)]),
        new("3DO","Opera · Panasonic FZ-10.",[Bios("panafz10.bin","51f2f43ae2f3508a14d9f56597e2d3ce")]),
        new("PC Engine CD","Beetle PCE Fast · Super System Card 3.",[Bios("syscard3.pce","38179df8f4ac870017db21ebcbf53114")]),
        new("PC-FX","Beetle PC-FX · BIOS 1.00.",[Bios("pcfx.rom","08e36edbea28a017f79f8d4f7ff9b6d7")]),
        new("Neo Geo","Geolith · Use neogeo.zip for MVS or aes.zip for AES.",[new("neogeo.zip|aes.zip","BIOS archive")]),
        new("Neo Geo CD","Geolith · CDZ requires neocdz.zip. Front and top loaders also need neocd.zip.",
            [new("neocdz.zip"),new("neocd.zip",optional:true)]),
        new("ColecoVision","Gearcoleco · OS-7 BIOS.",[new("colecovision.rom|coleco.rom","BIOS",8192,"2c66f5911e5b42b8ebe113403548eee7")]),
        new("Intellivision","FreeIntv · Executive and graphics ROMs.",
            [Bios("exec.bin","62e761035cb657903761800f4437b8af"),Bios("grom.bin","0cd5946c6473e42e8e4c2137785e427f")]),
        new("Odyssey 2","O2EM · G7000 model.",[Bios("o2rom.bin","562d5ebf9e030a40d6fabfc2f33139fd")]),
        new("Atari Lynx","Handy · Boot image.",[Bios("lynxboot.img","fcd403db69f54290b51035d82f835e7b")]),
        new("Atari 5200","Atari800 · Optional BIOS.",[Bios("5200.rom","281f20ea4320404ec820fb7ec0693b38",true)]),
        new("Atari 7800","ProSystem · Optional USA BIOS.",[Bios("7800 BIOS (U).rom","0763f1ffb006ddbe32e52d497ee848ae",true)])
    ];
}

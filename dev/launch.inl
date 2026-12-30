    wchar_t exe[32768]{};
    const DWORD n=GetModuleFileNameW(nullptr,exe,32768);
    if(!n || n>=32768)return 2;
    const auto home=std::filesystem::path(exe).parent_path();
    std::filesystem::current_path(home);
    auto setting=[](const char* key,const char* value){
        if(!std::getenv(key))_putenv_s(key,value);
    };
    if(argc>1 && (std::strcmp(argv[1],"TST1")==0 || std::strcmp(argv[1],"TST2")==0 || std::strcmp(argv[1],"TST3")==0)){
        _putenv_s("TC3_SET",argv[1]);argc=1;
    }
    const char* set=std::getenv("TC3_SET");
    if(set && std::strcmp(set,"TST1")==0)tc3Set=1;
    else if(set && std::strcmp(set,"TST3")==0)tc3Set=3;
    else if(set && std::strcmp(set,"TST2")!=0)return 2;
    const auto base=tc3Set==2 ? home : home/(tc3Set==1?"TST1":"TST3");
    const auto source=std::filesystem::path(R"(D:\Emulatorer\Time Crisis 3)");
    for(const auto& path:{home/"tst1dvd0.chd",home/"timecrs3/tst1dvd0.chd",home/"timecrs3e/tst1dvd0.chd",home/"timecrs3u/tst1dvd0.chd",home/"tst1dvd0.iso",source/"NM00012 TST1 DVD0 (DVD-ROM).chd",source/"tst1dvd0.chd",source/"timecrs3/tst1dvd0.chd",source/"timecrs3e/tst1dvd0.chd",source/"timecrs3u/tst1dvd0.chd",source/"tst1dvd0.iso"})
        if(std::filesystem::is_regular_file(path)){setting("TC3_DVD",path.string().c_str());break;}
    if(!std::getenv("TC3_DVD") || !std::filesystem::is_regular_file(std::getenv("TC3_DVD")) || !std::filesystem::is_regular_file(base/"TC3.elf") || !std::filesystem::is_regular_file(base/"tc3-guest.dll")){
        if(!std::getenv("VPN3_HIDDEN_PROBE"))MessageBoxW(nullptr,L"Kontrollera spelmodulen, TC3.elf och DVD-filen.",L"Time Crisis 3",MB_ICONERROR);
        return 2;
    }
    tc3ProfileInit(home.c_str(),tc3Set);
    std::filesystem::current_path(base);
    std::fprintf(stderr,"[TC3] TST%d\n",tc3Set);
    for(auto key:{"VPN3_PLAY","TC4_TEST_INET_BACKOFF","TC4_TEST_ARCADE_IO","TC4_TEST_SYSTEM246_MAP","TC4_TEST_KZVU0",
            "PS2X_VU1_KZVU","TC4_TEST_SHARE_VU1","PS2X_VIF1_THREAD","PS2X_VIF1_SHARE_VU_RAM","PS2X_KZGS"})setting(key,"1");
    setting("VPN3_ASPECT_RATIO","4:3");
    setting("VPN3_RESOLUTION","720p");
    setting("VPN3_WINDOW_MODE","2");
    setting("VPN3_HD_UI","0");
    setting("VPN3_ARCADE_SAFE","0");
    setting("VPN3_GUIDE_FOCUS","0");
    setting("VPN3_VOLUME_MASTER","70");
    for(auto name:{"cache","screenshots","mc1"})std::filesystem::create_directories(name);
    setting("VPN3_SCREENSHOT_DIR",(home/"screenshots").string().c_str());
    setting("VPN3_DAEMON_IRX",(home/"rom0/DAEMON").string().c_str());
    setting("TC4_TEST_CHDR",(home/"chdr.dll").string().c_str());
    setting("PS2X_KZGS_CACHE",(home/"cache").string().c_str());
    setting("PS2X_KZGS_RESOURCES",(home/"resources").string().c_str());
    setting("TC3_GUN_DIR",(home/"profiles"/("TST"+std::to_string(tc3Set))/"guns").string().c_str());
    setting("VPN3_ARCADE_SRAM",(base/"sram.bin").string().c_str());


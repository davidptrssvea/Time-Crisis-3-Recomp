"""Adapt the local TC4 pause UI for TC3 without TC4 guest actions."""
def between(s,a,b,replacement):
    start=s.index(a)
    return s[:start]+replacement+s[s.index(b,start):]

def adapt(s):
    master='DrawMixerFader("Master volume", settings.master, 400,'
    if s.count(master)!=1:raise RuntimeError("Cannot locate master fader")
    s=s.replace(master,'DrawMixerFader("Master volume", settings.master, 100,')
    s='extern "C" bool tc3Timer(int);\n'+s
    s=between(s,'DrawMixerFader("Music"', 'void DrawDisplay(', """DrawMixerFader("Music", settings.music, 100, scale);
        DrawMixerFader("Voices", settings.voice, 100, scale);
        DrawMixerFader("Effects", settings.effects, 100, scale);
        ImGui::TextWrapped("Pre-mixed movies follow Master volume.");
    }

    """)
    s=between(s,'ImGui::Combo("Aspect ratio"', 'ImGui::TextDisabled("Display changes', '')
    s=between(s,'ImGui::Checkbox("VSync"', 'void DrawSightSettings(', '''ImGui::Checkbox("VSync", &settings.vsync);
    }

    ''')
    s=between(s,'if (ImGui::BeginTabItem("Controls"', 'ImGui::EndTabBar();', '''if (ImGui::BeginTabItem("Aim",nullptr,selectTab("Aim")))
                {
                    ImGui::PushItemWidth(itemWidth);
                    auto& opt=frame.settings;
                    DrawSightSettings(opt,0);
                    ImGui::SliderInt("Sensitivity",&opt.sensitivity[opt.secondCabinet],10,300,"%d%%",ImGuiSliderFlags_AlwaysClamp);
                    ImGui::SliderInt("Aim offset X",&opt.mouseAimOffsetX,-64,64,"%d px",ImGuiSliderFlags_AlwaysClamp);
                    ImGui::SliderInt("Aim offset Y",&opt.mouseAimOffsetY,-64,64,"%d px",ImGuiSliderFlags_AlwaysClamp);
                    ImGui::PopItemWidth();
                    ImGui::Checkbox("Press pedal to hide / reload",&opt.pedalHide);
                    ImGui::TextDisabled("Only during play. Start and menus use the normal pedal.");
                    ImGui::EndTabItem();
                }
                if(ImGui::BeginTabItem("Keys",nullptr,frame.menu.returnToKeys? ImGuiTabItemFlags_SetSelected : selectTab("Keys"))){
                    frame.menu.returnToKeys=false;
                    auto& menu=frame.menu;
                    const bool second=frame.settings.secondCabinet;
                    int bank=menu.keyboardMap()?1:0;
                    ImGui::SetNextItemWidth(itemWidth);
                    if(ImGui::Combo("Bindings",&bank,"Mouse + keyboard\\0Keyboard only\\0"))
                        (second?menu.p2Keyboard:menu.p1Keyboard)=bank==1;
                    auto& keys=frame.settings.keysFor(second,menu.keyboardMap());
                    if(ImGui::BeginTable("keys",2)){
                        for(int i=0;i<vpn3::ControlCount;++i){
                            if(i>=vpn3::AimLeft && !bank)continue;
                            ImGui::TableNextColumn();
                            ImGui::PushID(i);
                            const auto name=BindingName(keys[i])+"###bind";
                            if(ImGui::Button(name.c_str(),ImVec2(90*scale,0)))menu.binding=i;
                            ImGui::SameLine();
                            ImGui::TextUnformatted(vpn3::controlBindings[i].label);
                            ImGui::PopID();
                        }
                        ImGui::EndTable();
                    }
                    ImGui::Spacing();
                    ImGui::TextWrapped(!second && !std::getenv("TC4_LINK_ID") ? "Shared with local P1. Use different keys for P2." :
                        (std::getenv("TC4_LINK_LOCAL") ? "Keep P1 and P2 keys separate. Solo shares P1 bindings." : "Saved for this LAN player."));
                    ImGui::EndTabItem();
                }
                if(ImGui::BeginTabItem("Pad",nullptr,selectTab("Pad"))){
                    frame.menu.editSecond=frame.settings.secondCabinet;
                    DrawGamepadBindings(frame,itemWidth);
                    ImGui::EndTabItem();
                }
                if (ImGui::BeginTabItem("Chapters",nullptr,frame.input.opening && std::getenv("TC4_TEST_CHAPTER_TAB") ? ImGuiTabItemFlags_SetSelected : ImGuiTabItemFlags_None))
                {
                    DrawChapters(frame,scale);
                    ImGui::EndTabItem();
                }
                if (!std::getenv("TC3_LINK") && ImGui::BeginTabItem("Practice",nullptr,frame.input.opening && std::getenv("TC3_TEST_PRACTICE_TAB") ? ImGuiTabItemFlags_SetSelected : ImGuiTabItemFlags_None))
                {
                    ImGui::Checkbox("Refill ammunition",&frame.menu.practiceAmmo);
                    ImGui::Checkbox("Restore lost life points",&frame.menu.practiceLives);
                    bool frozen=tc3Timer(-1);
                    if(ImGui::Checkbox("Freeze countdown",&frozen))tc3Timer(frozen);
                    ImGui::TextWrapped("Solo practice lasts until switched off or you exit the game.");
                    ImGui::EndTabItem();
                }
                ''')
    s=between(s,'constexpr const char* chapterNames[]', 'void DrawChapters(', '''constexpr const char* chapterNames[] = {
        "Area 1","Area 2","Area 3", "Area 1","Area 2","Area 3", "Area 1","Area 2","Area 3","Final Battle"
    };

    ''')
    s=between(s,'const auto& names = chapterNames;', 'if (menu.chapterPeer)', 'const auto& names = chapterNames;\n        ')
    s=between(s,'std::snprintf(title, sizeof(title), (menu.practiceLives', 'if (menu.selectedChapter != index)', '''std::snprintf(title, sizeof(title), "%s##chapter%d", names[index-1], index);
                ''')
    s=between(s,'if (menu.practiceLives || menu.practiceAmmo)', 'if (ImGui::Button(menu.selectedChapter', '''ImGui::TextDisabled(menu.chapterLinked ? "Both players move together." : "Loading replaces the current area.");
        ''')
    s=s.replace('(menu.practiceLives || menu.practiceAmmo) ? "Start Practice" : ','')
    # The base theme uses the same color for FrameBg and Button.
    s=s.replace('menu.selectedChapter != ', 'menu.selectedChapter == ')
    s=s.replace('ImGuiCol_Button, ImGui::GetStyleColorVec4(ImGuiCol_FrameBg)', 'ImGuiCol_Button, IM_COL32(0,104,144,255)')
    # Expose the sensor settings separately so the Pad tab has room for all six actions.
    a=s.index('            TC4Gyro g;',s.index('if(gamepad && ImGui::BeginTabItem("Gyro aim")'))
    gyro=s[a:s.index('            ImGui::EndTabItem();',a)].replace('width','itemWidth')
    s=s.replace('                if (ImGui::BeginTabItem("Chapters",nullptr,frame.input.opening', """                if(ImGui::BeginTabItem("Gyro",nullptr,selectTab("Gyro"))){
                    const int player=frame.settings.secondCabinet;
                    """+gyro+"""
                    ImGui::EndTabItem();
                }
                if (ImGui::BeginTabItem("Chapters",nullptr,frame.input.opening""")
    s=between(s,'if(frame.menu.editSecond && !std::getenv("TC4_LINK_ID"))','ImGui::Spacing();','''if(auto mode=std::getenv("TC4_LINK_INPUT")){
            if(*mode!='1' && *mode!='2')ImGui::TextDisabled("Controller inactive in this input mode.");
        }
        ''')
    s=between(s,'int tile = settings.windowMode','} else {','ImGui::TextDisabled("Local window layout is set in the launcher.");\n        ')
    s=s.replace('Could not save local controls. Check folder permissions.', 'Profile error. Check the profile file and folder permissions.')
    s=s.replace('if (ImGui::BeginTabItem("Audio"))','''auto selectTab=[&](const char* name){
                    const char* requested=std::getenv("TC3_TEST_TAB");
                    return frame.input.opening && requested && std::string(requested)==name ? ImGuiTabItemFlags_SetSelected : ImGuiTabItemFlags_None;
                };
                if (ImGui::BeginTabItem("Audio"))''')
    s=s.replace('if(frame.menu.saveFailed) ImGui::TextWrapped','''if(!frame.menu.saveFailed && !frame.menu.chooseTest && !frame.menu.confirmQuit){
                if(auto profile=std::getenv("TC3_PROFILE_NAME"))
                    ImGui::TextColored(ImVec4(.42f,.84f,1.f,1.f),"%s    /    Saves on resume",profile);
            }
            if(frame.menu.saveFailed) ImGui::TextWrapped''')
    s=s.replace(' mouse button"', ' mouse"')
    s=s.replace('ImVec2(90*scale,0)','ImVec2(111*scale,0)')
    s=s.replace('if (menu.unsupportedBinding || menu.conflict','''if(const auto peer=std::getenv("TC3_PEER_KEYS")){
                if(key>0 && keyboard==frame.settings.keyboardOnly && menu.binding!=vpn3::Fullscreen &&
                   menu.binding!=vpn3::Screenshot && std::string(peer).find(","+std::to_string(key)+",")!=std::string::npos)
                    menu.conflict=-1;
            }
            if (menu.unsupportedBinding || menu.conflict''')
    s=s.replace('if (frame.menu.conflict != vpn3::ControlCount)','''if (frame.menu.conflict<0)
                        ImGui::TextWrapped("The other player uses this key.");
                    else if (frame.menu.conflict != vpn3::ControlCount)''')
    s=s.replace('ImGui::Checkbox("VSync", &settings.vsync);', """ImGui::Checkbox("VSync", &settings.vsync);
        ImGui::SameLine(width + ImGui::GetStyle().WindowPadding.x);
        ImGui::Checkbox("HD HUD",&settings.hdUI);""")
    s=between(s,'ImGui::Combo("Resolution", &settings.resolution', 'ImGui::TextDisabled("Display changes', r"""
        const bool pair=std::getenv("TC4_LINK_ID")!=nullptr;
        ImGui::Combo("Resolution",&settings.resolution,pair?"Original\0" "720p\0" "1080p\0" "4K\0" "6x\0":
            "Original\0" "720p\0" "1080p\0" "4K\0" "6x\0" "2560 x 1080\0" "3440 x 1440\0");
        ImGui::Combo("Camera",&settings.arcadeSafe,pair?"Original\0" "16:9 Wide\0":"Original\0" "16:9 Wide\0" "21:9 Preview\0");
        """)
    from diagnostic import screen
    return screen(s).replace('ImGui::TextUnformatted("PAUSED")','ImGui::TextUnformatted("TC3    /    PAUSED")')


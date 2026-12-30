"""Keep TC4's pause handshake, including TC3's parked i.Link thread."""
def engine(s):
    def edit(old,new):
        nonlocal s
        assert s.count(old)==1,old
        s=s.replace(old,new)
    edit('m_eeScheduler->paused() && chapterStatus.load()>0',
         '(m_eeScheduler->paused() || tc3LinkParked()) && chapterStatus.load()>0')
    # Hidden tests drive the same confirmation button as a user. 0 restarts.
    edit('bool pauseTestStarted = false;', '''bool pauseTestStarted = false;
    const char* plan=pauseTestTick ? std::getenv("TC3_QA_PLAN") : nullptr;
    uint64_t playableSince=0;
    int plannedChoice=0;''')
    edit('const bool testOpen = pauseTestTick && !pauseTestStarted && frame >= pauseTestTick;', '''bool testOpen = pauseTestTick && !pauseTestStarted && frame >= pauseTestTick;
            if(plan){
                testOpen=false;
                if(pauseMenu || chapterCurtain.load() || !chapterStatus.load())playableSince=0;
                else if(!playableSince)playableSince=frame;
                else if(frame>=pauseTestTick && frame>=playableSince+(*plan ? 115 : 240)){
                    if(!*plan){
                        std::fprintf(stderr,"[chapter QA] completed at %llu\\n",(unsigned long long)frame);
                        requestStop();break;
                    }
                    plannedChoice=*plan=='0'?chapterStatus.load():*plan=='A'?10:*plan-'0';
                    pauseTestStep=0;
                    testOpen=true;
                }
            }''')
    edit('auto input = vpn3PauseInput(!pauseMenuPresented,', '''if(plan && pauseState.chapterReady)pauseState.selectedChapter=plannedChoice;
                    auto input = vpn3PauseInput(!pauseMenuPresented,''')
    edit('loadChapter(choice);','''loadChapter(choice);
                            if(plan)++plan;''')
    edit('pauseSettings.crt = vpn3::setting("VPN3_TEST_PAUSE_CRT"', 'if(!plan)pauseSettings.crt = vpn3::setting("VPN3_TEST_PAUSE_CRT"')
    edit('if (!pauseTestMixer)','if(!plan){\n                            if (!pauseTestMixer)')
    edit('pauseSettings.showFps = true;', 'pauseSettings.showFps = true;\n                            }')
    return s

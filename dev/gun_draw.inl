        const auto& gun=tc3gun::prompt;
        if(!frame.input.secondTest && gun.gun && gun.target>=0){
            const auto target=at(gun.x*W,gun.y*H);
            draw->AddCircleFilled(target,25*s,panel);
            draw->AddCircle(target,21*s,gold,48,3*s);
            draw->AddCircleFilled(target,5*s,white);
            char guide[128];
            std::snprintf(guide,sizeof(guide),"P%d    /    CALIBRATION    %d of 5",settings.secondCabinet?2:1,gun.target+1);
            const float top=gun.target==4?H*.70f:H*.43f;
            draw->AddRectFilled(at(W*.5f-210,top),at(W*.5f+210,top+84),panel,8*s);
            label(W*.5f,top+12,21,accent,guide,.5f);
            label(W*.5f,top+44,17,white,"Shoot the gold target     /     Esc to cancel",.5f);
            draw->PopClipRect();
            return;
        }

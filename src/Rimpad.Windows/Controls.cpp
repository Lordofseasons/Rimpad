#define NOMINMAX
#include <windows.h>
#include <mmdeviceapi.h>
#include <endpointvolume.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Media.Control.h>
#include <algorithm>
#include <cmath>
#include <string>
#include <memory>
using namespace winrt;
using namespace Windows::Media::Control;
using Manager=GlobalSystemMediaTransportControlsSessionManager;
using Session=GlobalSystemMediaTransportControlsSession;
#define API extern "C" __declspec(dllexport)
struct Target {
    com_ptr<IMMDeviceEnumerator> devices;
    com_ptr<IAudioEndpointVolume> volume;
    std::wstring id;
    Manager manager{nullptr};
    Session session{nullptr};
    int64_t origin{};
    com_ptr<IMMDevice> endpoint(std::wstring& name){
        com_ptr<IMMDevice> d;
        check_hresult(devices->GetDefaultAudioEndpoint(eRender,eMultimedia,d.put()));
        LPWSTR raw=nullptr;
        check_hresult(d->GetId(&raw));
        std::unique_ptr<wchar_t,decltype(&CoTaskMemFree)> hold(raw,CoTaskMemFree);
        name=raw;
        return d;
    }
    int level(){
        float f=0;
        check_hresult(volume->GetMasterVolumeLevelScalar(&f));
        return int(std::round(f*100));
    }
    bool bounds(int64_t& lo,int64_t& hi,bool capture){
        if(!session || !session.GetPlaybackInfo().Controls().IsPlaybackPositionEnabled())return false;
        auto t=session.GetTimelineProperties();
        lo=std::max(t.StartTime().count(),t.MinSeekTime().count());
        hi=std::min(t.EndTime().count(),t.MaxSeekTime().count());
        if(capture)origin=t.Position().count();
        return lo>=0 && hi>lo && origin>=lo && origin<=hi;
    }
};
API int BeginControl(int media,Target** result,int* level) noexcept {
    try{
        auto t=std::make_unique<Target>();
        if(media){
            auto request=Manager::RequestAsync();
            if(request.wait_for(std::chrono::milliseconds(800))!=Windows::Foundation::AsyncStatus::Completed){request.Cancel();return 1;}
            t->manager=request.GetResults();
            t->session=t->manager.GetCurrentSession();
            int64_t a,b;
            if(!t->session || (media==1 && !t->bounds(a,b,true)))return 1;
            *level=0;
        }else{
            check_hresult(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_ALL,IID_PPV_ARGS(t->devices.put())));
            auto d=t->endpoint(t->id);
            check_hresult(d->Activate(__uuidof(IAudioEndpointVolume),CLSCTX_ALL,nullptr,t->volume.put_void()));
            *level=t->level();
        }
        *result=t.release();return 0;
    }catch(...){return 1;}
}
API void EndControl(Target* t) noexcept {delete t;}
API int ToggleControl(Target* t,int(*valid)(),int* muted) noexcept {
    try{
        if(t->volume){
            BOOL before=FALSE,after=FALSE;
            check_hresult(t->volume->GetMute(&before));
            std::wstring id;
            t->endpoint(id);
            if(id!=t->id || !valid())return 2;
            check_hresult(t->volume->SetMute(!before,nullptr));
            check_hresult(t->volume->GetMute(&after));
            *muted=after?1:0;
            return bool(after)!=bool(before)?0:3;
        }
        auto info=t->session.GetPlaybackInfo();
        auto controls=info.Controls();
        bool playing=info.PlaybackStatus()==GlobalSystemMediaTransportControlsSessionPlaybackStatus::Playing;
        bool toggle=controls.IsPlayPauseToggleEnabled();
        if(!toggle && !(playing?controls.IsPauseEnabled():controls.IsPlayEnabled()))return 1;
        auto current=t->manager.GetCurrentSession();
        if(!current || current.as<::IUnknown>().get()!=t->session.as<::IUnknown>().get() || !valid())return 2;
        auto op=toggle?t->session.TryTogglePlayPauseAsync():(playing?t->session.TryPauseAsync():t->session.TryPlayAsync());
        if(op.wait_for(std::chrono::milliseconds(800))!=Windows::Foundation::AsyncStatus::Completed){op.Cancel();return 3;}
        return op.GetResults()?0:1;
    }catch(...){return 3;}
}
API int64_t SeekTarget(int64_t base,int seconds,int64_t lo,int64_t hi){
    int64_t delta=int64_t(seconds)*10000000;
    return base+std::clamp(delta,lo-base,hi-base);
}
API int ApplyControl(Target* t,int value,int(*valid)(),int* actual) noexcept {
    try{
        if(t->volume){
            std::wstring name;
            t->endpoint(name);
            if(name!=t->id || !valid())return 2;
            check_hresult(t->volume->SetMasterVolumeLevelScalar(std::clamp(value,0,100)/100.f,nullptr));
            *actual=t->level();
        }else{
            int64_t lo,hi;
            if(!t->bounds(lo,hi,false))return 1;
            auto target=SeekTarget(t->origin,value,lo,hi);
            auto current=t->manager.GetCurrentSession();
            if(!current || current.as<::IUnknown>().get()!=t->session.as<::IUnknown>().get() || !valid())return 2;
            auto op=t->session.TryChangePlaybackPositionAsync(target);
            if(op.wait_for(std::chrono::milliseconds(900))!=Windows::Foundation::AsyncStatus::Completed){op.Cancel();return 3;}
            if(!op.GetResults())return 1;
            *actual=int((target-t->origin)/10000000);
        }
        return 0;
    }catch(...){return 3;}
}

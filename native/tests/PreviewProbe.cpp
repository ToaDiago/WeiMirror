#include "Renderer/D3D11PreviewRenderer.h"
#include "Logging.h"
#include <chrono>
#include <iostream>
#include <stdexcept>
#include <thread>
int main(int argc,char** argv) {
    try {
        if(argc!=2) return 2;
        auto window=reinterpret_cast<HWND>(std::stoull(argv[1]));
        DWORD owner{};GetWindowThreadProcessId(window,&owner);
        if(!IsWindow(window)||owner==GetCurrentProcessId()) throw std::runtime_error("requires a live window in another process");
        auto frame=std::make_shared<iPhoneMirror::media::DecodedFrame>();
        frame->width=64;frame->height=64;frame->stride=64;
        frame->nv12.assign(64*64*3/2,128);frame->timestamp_100ns=1;
        {
            iPhoneMirror::renderer::D3D11PreviewRenderer renderer(window,[frame]{return frame;});
            std::this_thread::sleep_for(std::chrono::milliseconds(600));
            renderer.request_refresh();
            std::this_thread::sleep_for(std::chrono::milliseconds(200));
        }
        iPhoneMirror::logging::shutdown();
        std::cout<<"PASS production D3D11 renderer initializes for a foreign-process preview HWND\n";
        return 0;
    }catch(const std::exception& e){iPhoneMirror::logging::shutdown();std::cerr<<e.what()<<'\n';return 1;}
}

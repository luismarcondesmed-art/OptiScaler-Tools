// Drives the real DLSS Enabler (through OptiScaler, as Darner does) with a calculated scene: a camera behind a car on a road.
// Build: cl /O2 /EHsc /std:c++17 [/DFULL for 3440x1440] DarnerGuidesTest.cpp. Put the EXE beside a package whose OptiScaler.dll is named dxgi.dll, with
// FGInput=nvngxfg, FGNvngxReplacement=DarnerDlssEnabler and the adapter installed. Options: count=1|2 speed= lift= pitch= cam= night planar out=<name>.
// The exact in-between picture can be calculated too, so what the generator does wrong under the car is measured. No game involved.
#include <windows.h>
#include <d3d12.h>
#include <d3d12sdklayers.h>
#include <math.h>
#include <stdio.h>
#include <string.h>
#include <stdlib.h>
#include <vector>
#include <thread>
#include <string>
#include <stddef.h>
typedef unsigned int Result;
struct Parameters
{
    virtual void Set(const char*, unsigned long long) = 0;
    virtual void Set(const char*, float) = 0;
    virtual void Set(const char*, double) = 0;
    virtual void Set(const char*, unsigned int) = 0;
    virtual void Set(const char*, int) = 0;
    virtual void Set(const char*, struct ID3D11Resource*) = 0;
    virtual void Set(const char*, struct ID3D12Resource*) = 0;
    virtual void Set(const char*, void*) = 0;
    virtual Result Get(const char*, unsigned long long*) const = 0;
    virtual Result Get(const char*, float*) const = 0;
    virtual Result Get(const char*, double*) const = 0;
    virtual Result Get(const char*, unsigned int*) const = 0;
    virtual Result Get(const char*, int*) const = 0;
    virtual Result Get(const char*, struct ID3D11Resource**) const = 0;
    virtual Result Get(const char*, struct ID3D12Resource**) const = 0;
    virtual Result Get(const char*, void**) const = 0;
    virtual void Reset() = 0;
};
#pragma comment(lib,"d3d12.lib")
#ifdef FULL
static const int W=3440,H=1440,RW=2296,RH=960;
#else
static const int W=1720,H=720,RW=1148,RH=480;
#endif
static bool layer=false,planar=false;static float grain=0; // of the picture given to the generator, not of the exact one
static float speed=0.75f,lift=2.2f,pitch=0.21f,camSpeed=0,shadowOut=0.6f; static bool night=false;static int ideal=0;
static const float nearZ=0.1f,back=5.2f;
struct V{float x,y,z;};
static float fy(){return 1/tanf(0.5f*0.87f);} static float fx(){return fy()*H/W;}
struct Cam{V p;float c,s;};
static Cam cam(float t){float a=pitch+camSpeed*t;return {{0.25f,lift+camSpeed*t*5,speed*t-back},cosf(a),sinf(a)};}
// View: x right, y up, z ahead; the camera looks down by the pitch.
static V toView(const Cam&k,V w){float y=w.y-k.p.y,z=w.z-k.p.z;return {w.x-k.p.x,y*k.c+z*k.s,z*k.c-y*k.s};}
static V toWorld(const Cam&k,V d){return {d.x,d.y*k.c-d.z*k.s,d.z*k.c+d.y*k.s};}
static float hashf(int x,int y){unsigned h=x*374761393u+y*668265263u;h=(h^(h>>13))*1274126177u;return ((h^(h>>16))&0xffff)/65535.f;}
static float noise(float x,float y){float fx_=floorf(x),fy_=floorf(y);int i=(int)fx_,j=(int)fy_;float a=x-fx_,b=y-fy_;return (hashf(i,j)*(1-a)+hashf(i+1,j)*a)*(1-b)+(hashf(i,j+1)*(1-a)+hashf(i+1,j+1)*a)*b;}
struct Hit{V col;float z;bool car;V at;};
static Hit trace(float t,float u,float v){
  Cam k=cam(t);V d=toWorld(k,{(u*2-1)/fx(),(1-v*2)/fy(),1});float rear=speed*t;Hit h{{0.25f,0.35f,0.7f},1e6f,false,{0,0,0}};
  if(d.y<-1e-4f){float s=-k.p.y/d.y;V a{k.p.x+d.x*s,0,k.p.z+d.z*s};
    if(s<400){float n=0.5f*noise(a.x*12,a.z*12)+0.3f*noise(a.x*40,a.z*40)+0.2f*noise(a.x*3,a.z*3);float g=0.25f+0.25f*n;V c{g,g*0.97f,g*0.92f};
      if(a.x>0.25f&&a.x<0.42f)c={0.9f,0.9f,0.88f};
      if(fabsf(a.x+2.2f)<0.08f)c={0.85f,0.65f,0.1f};
      if(a.x>-1.05f&&a.x<1.25f&&a.z>rear-shadowOut&&a.z<rear+4.7f){c.x*=0.22f;c.y*=0.22f;c.z*=0.24f;}
      h={c,s,false,a};}}
  // The car's box, by slabs.
  float lo[3]={-0.95f,0.35f,rear},hi[3]={0.95f,1.35f,rear+4.6f},o[3]={k.p.x,k.p.y,k.p.z},dd[3]={d.x,d.y,d.z},a=0,b=1e6f;int ax=-1;
  for(int i=0;i<3;i++){float q0=(lo[i]-o[i])/dd[i],q1=(hi[i]-o[i])/dd[i];if(q0>q1){float w=q0;q0=q1;q1=w;}if(q0>a){a=q0;ax=i;}if(q1<b)b=q1;}
  if(a<b&&a<h.z&&ax>=0){V p{o[0]+d.x*a,o[1]+d.y*a,o[2]+d.z*a};V c{0.05f,0.05f,0.06f};
    if(ax==2){if(p.y<0.62f)c={0.75f,0.78f,0.85f};if(fabsf(p.x)<0.26f&&p.y<0.6f&&p.y>0.42f){c={0.95f,0.8f,0.35f};int i=(int)floorf((p.x+0.26f)/0.04f);if((i%2)&&p.y>0.45f&&p.y<0.57f)c={0.7f,0.05f,0.05f};}
      if(fabsf(p.x)>0.78f&&p.y>0.7f&&p.y<1.05f)c={1,0.1f,0.08f};}
    else if(ax==1)c={0.12f+0.05f*noise(p.x*20,(p.z-rear)*6),0.12f,0.13f};
    h={c,a,true,p};}
  return h;}
template<class F>static void rows(int n,F f){int m=(int)std::thread::hardware_concurrency()-1;if(m<1)m=1;std::vector<std::thread>t;for(int i=0;i<m;i++)t.emplace_back([=]{for(int y=i;y<n;y+=m)f(y);});for(auto&x:t)x.join();}
static void picture(float t,std::vector<unsigned>&o){o.resize(W*H);unsigned*p=o.data();rows(H,[=](int y){for(int x=0;x<W;x++){float r=0,g=0,b=0;for(int s=0;s<4;s++){Hit h=trace(t,(x+0.25f+0.5f*(s&1))/W,(y+0.25f+0.5f*(s>>1))/H);r+=h.col.x;g+=h.col.y;b+=h.col.z;}
  float q=night?0.35f:1;auto e=[&](float v){v=powf(v*q/4,1/1.6f);return (unsigned)(255*(v>1?1:v)+0.5f);};p[y*W+x]=e(r)|e(g)<<8|e(b)<<16|255u<<24;}});}
static unsigned short half(float v){unsigned b;memcpy(&b,&v,4);int e=(int)((b>>23)&255)-112;if(e<=0)return 0;return (unsigned short)(((b>>16)&0x8000)|(e<<10)|((b>>13)&0x3ff));}
static void guides(float t,std::vector<float>&z,std::vector<unsigned>&m){z.resize(RW*RH);m.resize(RW*RH);float*zp=z.data();unsigned*mp=m.data();rows(RH,[=](int y){for(int x=0;x<RW;x++){
  float u=(x+0.5f)/RW,v=(y+0.5f)/RH;Hit h=trace(t,u,v);zp[y*RW+x]=h.z>=1e6f?0:nearZ/h.z;float mx=0,my=0;V w=h.at;if(h.z<1e6f){bool sh=!h.car&&w.x>-1.05f&&w.x<1.25f&&w.z>speed*t-shadowOut&&w.z<speed*t+4.7f;if(h.car||((ideal&2)&&sh))w.z-=speed;V q=toView(cam(t-1),w);if(q.z>0.01f){if((ideal&1)&&!h.car&&!((ideal&2)&&sh))zp[y*RW+x]=nearZ/q.z;mx=((q.x/q.z*fx()*0.5f+0.5f)-u)*RW;my=((0.5f-q.y/q.z*fy()*0.5f)-v)*RH;}}
  mp[y*RW+x]=half(mx)|(unsigned)half(my)<<16;}});}
typedef float M[4][4];
static void mul(const M a,const M b,M o){for(int i=0;i<4;i++)for(int j=0;j<4;j++){o[i][j]=0;for(int k=0;k<4;k++)o[i][j]+=a[i][k]*b[k][j];}}
// Row vectors, as Darner gives them: clip of one camera to that of another.
static void clipTo(float from,float to,M o){Cam a=cam(from),b=cam(to);M pi={{1/fx(),0,0,0},{0,1/fy(),0,0},{0,0,0,1/nearZ},{0,0,1,0}},p={{fx(),0,0,0},{0,fy(),0,0},{0,0,0,1},{0,0,nearZ,0}},v;
  V ex=toView(b,{b.p.x+1,b.p.y,b.p.z}),wy=toWorld(a,{0,1,0}),wz=toWorld(a,{0,0,1});V ey=toView(b,{b.p.x,b.p.y+wy.y,b.p.z+wy.z}),ez=toView(b,{b.p.x,b.p.y+wz.y,b.p.z+wz.z}),e0=toView(b,a.p);
  V r[4]={ex,ey,ez,e0};for(int i=0;i<4;i++){v[i][0]=r[i].x;v[i][1]=r[i].y;v[i][2]=r[i].z;v[i][3]=i==3?1.f:0.f;}M t;mul(pi,v,t);mul(t,p,o);}
#define HR(x) do{HRESULT hr_=(x);if(FAILED(hr_)){printf("FAIL %s 0x%08X line %d\n",#x,(unsigned)hr_,__LINE__);fflush(stdout);ExitProcess(2);}}while(0)
static ID3D12Device*dev;static ID3D12GraphicsCommandList*li;
static ID3D12Resource*tex(int w,int h,DXGI_FORMAT f,D3D12_RESOURCE_FLAGS fl,D3D12_RESOURCE_STATES s){D3D12_HEAP_PROPERTIES hp{D3D12_HEAP_TYPE_DEFAULT};D3D12_RESOURCE_DESC d{};d.Dimension=D3D12_RESOURCE_DIMENSION_TEXTURE2D;d.Width=w;d.Height=h;d.DepthOrArraySize=1;d.MipLevels=1;d.Format=f;d.SampleDesc.Count=1;d.Flags=fl;ID3D12Resource*r;HR(dev->CreateCommittedResource(&hp,D3D12_HEAP_FLAG_NONE,&d,s,nullptr,IID_PPV_ARGS(&r)));return r;}
static ID3D12Resource*buf(size_t n,bool up,void**p){D3D12_HEAP_PROPERTIES hp{up?D3D12_HEAP_TYPE_UPLOAD:D3D12_HEAP_TYPE_READBACK};D3D12_RESOURCE_DESC d{};d.Dimension=D3D12_RESOURCE_DIMENSION_BUFFER;d.Width=n;d.Height=1;d.DepthOrArraySize=1;d.MipLevels=1;d.SampleDesc.Count=1;d.Layout=D3D12_TEXTURE_LAYOUT_ROW_MAJOR;ID3D12Resource*r;HR(dev->CreateCommittedResource(&hp,D3D12_HEAP_FLAG_NONE,&d,up?D3D12_RESOURCE_STATE_GENERIC_READ:D3D12_RESOURCE_STATE_COPY_DEST,nullptr,IID_PPV_ARGS(&r)));HR(r->Map(0,nullptr,p));return r;}
static void turn(ID3D12Resource*r,D3D12_RESOURCE_STATES a,D3D12_RESOURCE_STATES b){D3D12_RESOURCE_BARRIER x{};x.Transition={r,D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,a,b};li->ResourceBarrier(1,&x);}
static size_t pitch256(size_t n){return (n+255)&~(size_t)255;}
static void upload(ID3D12Resource*dst,ID3D12Resource*b,void*mem,const void*src,int w,int h,DXGI_FORMAT f){size_t p=pitch256(w*4);for(int y=0;y<h;y++)memcpy((char*)mem+y*p,(const char*)src+y*w*4,w*4);D3D12_TEXTURE_COPY_LOCATION d{dst,D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX},s{b,D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT};s.PlacedFootprint.Footprint={f,(UINT)w,(UINT)h,1,(UINT)p};li->CopyTextureRegion(&d,0,0,0,&s,nullptr);}
static void ppm(const std::string&n,const unsigned*p){FILE*f;if(fopen_s(&f,n.c_str(),"wb"))return;fprintf(f,"P6 %d %d 255\n",W,H);std::vector<unsigned char>o(W*H*3);for(int i=0;i<W*H;i++){o[i*3]=p[i]&255;o[i*3+1]=p[i]>>8&255;o[i*3+2]=p[i]>>16&255;}fwrite(o.data(),1,o.size(),f);fclose(f);}
int main(int c,char**v){
  int count=1,frames=7;std::string out="";for(int i=1;i<c;i++){std::string a=v[i];auto e=a.find('=');std::string k=a.substr(0,e),x=e==std::string::npos?"":a.substr(e+1);if(k=="count")count=atoi(x.c_str());if(k=="frames")frames=atoi(x.c_str());if(k=="speed")speed=(float)atof(x.c_str());if(k=="lift")lift=(float)atof(x.c_str());if(k=="pitch")pitch=(float)atof(x.c_str());if(k=="cam")camSpeed=(float)atof(x.c_str());if(k=="shadow")shadowOut=(float)atof(x.c_str());if(k=="night")night=true;if(k=="layer")layer=true;if(k=="planar")planar=true;if(k=="grain")grain=(float)atof(x.c_str());if(k=="ideal")ideal=atoi(x.c_str());if(k=="out")out=x;}
  wchar_t dir[MAX_PATH];GetModuleFileNameW(nullptr,dir,MAX_PATH);*wcsrchr(dir,L'\\')=0;if(!LoadLibraryW((std::wstring(dir)+L"\\dxgi.dll").c_str())){printf("no OptiScaler\n");return 2;}
  auto create=(PFN_D3D12_CREATE_DEVICE)GetProcAddress(LoadLibraryW(L"d3d12.dll"),"D3D12CreateDevice");
  if(layer){ID3D12Debug*dbg;if(SUCCEEDED(((PFN_D3D12_GET_DEBUG_INTERFACE)GetProcAddress(GetModuleHandleW(L"d3d12.dll"),"D3D12GetDebugInterface"))(IID_PPV_ARGS(&dbg)))){dbg->EnableDebugLayer();printf("debug layer on\n");}else printf("no debug layer\n");}
  HR(create(nullptr,D3D_FEATURE_LEVEL_12_0,IID_PPV_ARGS(&dev)));ID3D12CommandQueue*q;D3D12_COMMAND_QUEUE_DESC qd{};HR(dev->CreateCommandQueue(&qd,IID_PPV_ARGS(&q)));ID3D12CommandAllocator*al;HR(dev->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT,IID_PPV_ARGS(&al)));HR(dev->CreateCommandList(0,D3D12_COMMAND_LIST_TYPE_DIRECT,al,nullptr,IID_PPV_ARGS(&li)));
  ID3D12Fence*fe;HR(dev->CreateFence(0,D3D12_FENCE_FLAG_NONE,IID_PPV_ARGS(&fe)));UINT64 fv=0;HANDLE ev=CreateEventW(nullptr,0,0,nullptr);
  auto run=[&]{HR(li->Close());ID3D12CommandList*ls[]={li};q->ExecuteCommandLists(1,ls);HR(q->Signal(fe,++fv));HR(fe->SetEventOnCompletion(fv,ev));if(WaitForSingleObject(ev,8000)){printf("GPU timeout 0x%08X\n",(unsigned)dev->GetDeviceRemovedReason());fflush(stdout);ExitProcess(3);}HR(al->Reset());HR(li->Reset(al,nullptr));};
  HMODULE ngx=LoadLibraryW(L"_nvngx.dll");if(!ngx){printf("no NGX\n");return 2;}
  char info[64]={};auto init=(Result(*)(const char*,int,const char*,const wchar_t*,ID3D12Device*,unsigned,void*))GetProcAddress(ngx,"NVSDK_NGX_D3D12_Init_ProjectID");wchar_t tmp[MAX_PATH];GetTempPathW(MAX_PATH,tmp);printf("init 0x%08X\n",init("6e0c1f52-5b0a-4c1e-9d63-2f1a7c9b4d10",0,"1.0",tmp,dev,0x15,info));
  Parameters*caps=nullptr,*m=nullptr;((Result(*)(Parameters**))GetProcAddress(ngx,"NVSDK_NGX_D3D12_GetCapabilityParameters"))(&caps);((Result(*)(Parameters**))GetProcAddress(ngx,"NVSDK_NGX_D3D12_AllocateParameters"))(&m);
  auto I=[&](const char*n,int x){m->Set((std::string("DLSSG.")+n).c_str(),x);};auto F=[&](const char*n,float x){m->Set((std::string("DLSSG.")+n).c_str(),x);};
  for(auto n:{"CreationNodeMask","VisibilityNodeMask","FreeMemOnReleaseFeature"})m->Set(n,1);m->Set("Width",W);m->Set("Height",H);I("BackbufferFormat",28);I("InternalWidth",RW);I("InternalHeight",RH);I("DynamicResolution",0);
  void*h=nullptr;printf("create 0x%08X\n",((Result(*)(ID3D12GraphicsCommandList*,int,Parameters*,void**))GetProcAddress(ngx,"NVSDK_NGX_D3D12_CreateFeature"))(li,11,m,&h));run();
  auto SR=(D3D12_RESOURCE_STATES)0xC0,CD=D3D12_RESOURCE_STATE_COPY_DEST,CS=D3D12_RESOURCE_STATE_COPY_SOURCE,UA=D3D12_RESOURCE_STATE_UNORDERED_ACCESS;
  auto*bb=tex(W,H,DXGI_FORMAT_R8G8B8A8_UNORM,D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS,SR);auto*depth=tex(RW,RH,planar?DXGI_FORMAT_R32G8X24_TYPELESS:DXGI_FORMAT_R32_TYPELESS,D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL,SR);auto*mv=tex(RW,RH,DXGI_FORMAT_R16G16_FLOAT,D3D12_RESOURCE_FLAG_NONE,SR);
  std::vector<ID3D12Resource*>o;for(int i=0;i<count;i++)o.push_back(tex(W,H,DXGI_FORMAT_R8G8B8A8_UNORM,D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS,UA));
  void*pb,*pd,*pm,*pr;size_t rp=pitch256(W*4);auto*ub=buf(rp*H,true,&pb);auto*ud=buf(pitch256(RW*4)*RH,true,&pd);auto*um=buf(pitch256(RW*4)*RH,true,&pm);auto*rb=buf(rp*H*count,false,&pr);
  M same,toP,fromP,pc={{fx(),0,0,0},{0,fy(),0,0},{0,0,0,1},{0,0,nearZ,0}},cp={{1/fx(),0,0,0},{0,1/fy(),0,0},{0,0,0,1/nearZ},{0,0,1,0}};for(int i=0;i<4;i++)for(int j=0;j<4;j++)same[i][j]=i==j?1.f:0.f;
  auto eval=(Result(*)(ID3D12GraphicsCommandList*,void*,Parameters*,void*))GetProcAddress(ngx,"NVSDK_NGX_D3D12_EvaluateFeature");
  ID3D12QueryHeap*qh;D3D12_QUERY_HEAP_DESC qhd{D3D12_QUERY_HEAP_TYPE_TIMESTAMP,2,0};HR(dev->CreateQueryHeap(&qhd,IID_PPV_ARGS(&qh)));void*pt;auto*rt=buf(16,false,&pt);UINT64 hz;q->GetTimestampFrequency(&hz);double ms=0,least=1e9;int nms=0;
  double sum=0,sumAll=0,blend=0;int n=0;std::vector<unsigned>pic,prev,mot,want;std::vector<float>z;
  for(int f=0;f<frames;f++){
    picture((float)f,pic);guides((float)f,z,mot);clipTo((float)f,(float)f-1,toP);clipTo((float)f-1,(float)f,fromP);
    if(grain>0)for(size_t i=0;i<pic.size();i++){float n=1+grain*(hashf((int)i,f*7919+13)*2-1);unsigned c=0xff000000u;for(int b=0;b<24;b+=8){float q=(pic[i]>>b&255)*n+0.5f;c|=(unsigned)(q>255?255:q)<<b;}pic[i]=c;}
    turn(bb,SR,CD);turn(depth,SR,CD);turn(mv,SR,CD);upload(bb,ub,pb,pic.data(),W,H,DXGI_FORMAT_R8G8B8A8_UNORM);upload(depth,ud,pd,z.data(),RW,RH,planar?DXGI_FORMAT_R32_TYPELESS:DXGI_FORMAT_R32_FLOAT);upload(mv,um,pm,mot.data(),RW,RH,DXGI_FORMAT_R16G16_FLOAT);turn(bb,CD,SR);turn(depth,CD,SR);turn(mv,CD,SR);
    m->Set("DLSSG.Backbuffer",(ID3D12Resource*)bb);m->Set("DLSSG.MVecs",(ID3D12Resource*)mv);m->Set("DLSSG.Depth",(ID3D12Resource*)depth);
    for(auto x:{"HUDLess","UI","UIAlpha","OutputReal","OutputDisableInterpolation","BidirectionalDistortionField"})m->Set((std::string("DLSSG.")+x).c_str(),(ID3D12Resource*)nullptr);
    m->Set("DLSSG.CameraViewToClip",(void*)pc);m->Set("DLSSG.ClipToCameraView",(void*)cp);m->Set("DLSSG.ClipToLensClip",(void*)same);m->Set("DLSSG.ClipToPrevClip",(void*)toP);m->Set("DLSSG.PrevClipToClip",(void*)fromP);
    for(auto x:{"JitterOffsetX","JitterOffsetY","CameraPinholeOffsetX","CameraPinholeOffsetY","CameraUpX","CameraRightY","CameraRightZ","CameraFwdX"})F(x,0);F("MvecScaleX",1);F("MvecScaleY",1);
    Cam k=cam((float)f);V up=toWorld(k,{0,1,0}),fw=toWorld(k,{0,0,1});F("CameraPosX",k.p.x);F("CameraPosY",k.p.y);F("CameraPosZ",k.p.z);F("CameraUpY",up.y);F("CameraUpZ",up.z);F("CameraRightX",1);F("CameraFwdY",fw.y);F("CameraFwdZ",fw.z);
    F("CameraNear",nearZ);F("CameraFar",10000);F("CameraFOV",0.87f);F("CameraAspectRatio",(float)W/H);
    I("MultiFrameCount",count);I("ColorBuffersHDR",0);I("DepthInverted",1);I("CameraMotionIncluded",1);for(auto x:{"NotRenderingGameFrames","OrthoProjection","MvecDilated","MvecJittered","MenuDetectionEnabled","BackbufferSubrectBaseX","BackbufferSubrectBaseY","MVecsSubrectBaseX","MVecsSubrectBaseY","DepthSubrectBaseX","DepthSubrectBaseY"})I(x,0);
    I("BackbufferSubrectWidth",W);I("BackbufferSubrectHeight",H);for(auto x:{"MVecs","Depth"}){I((std::string(x)+"SubrectWidth").c_str(),RW);I((std::string(x)+"SubrectHeight").c_str(),RH);}
    li->EndQuery(qh,D3D12_QUERY_TYPE_TIMESTAMP,0);
    for(int g=0;g<count;g++){m->Set("DLSSG.OutputInterpolated",o[g]);I("MultiFrameIndex",g+1);I("Reset",f==0&&g==0);Result r=eval(li,h,m,nullptr);if(r!=1)printf("evaluate 0x%08X\n",r);}
    li->EndQuery(qh,D3D12_QUERY_TYPE_TIMESTAMP,1);li->ResolveQueryData(qh,D3D12_QUERY_TYPE_TIMESTAMP,0,2,rt,0);
    for(int g=0;g<count;g++){turn(o[g],UA,CS);D3D12_TEXTURE_COPY_LOCATION s{o[g],D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX},d{rb,D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT};d.PlacedFootprint={rp*H*g,{DXGI_FORMAT_R8G8B8A8_UNORM,(UINT)W,(UINT)H,1,(UINT)rp}};li->CopyTextureRegion(&d,0,0,0,&s,nullptr);turn(o[g],CS,UA);}
    run();if(f>1){double one=(((UINT64*)pt)[1]-((UINT64*)pt)[0])*1000.0/hz;ms+=one;nms++;if(one<least)least=one;}
    if(f>=4)for(int g=0;g<count;g++){picture(f-1+(g+1.f)/(count+1),want);std::vector<unsigned>got(W*H);for(int y=0;y<H;y++)memcpy(&got[y*W],(char*)pr+rp*(H*g+y),W*4);
      double e=0,all=0,bl=0;int ne=0;for(int y=0;y<H;y++)for(int x=0;x<W;x++){int d=0,b=0;for(int s=0;s<24;s+=8){int w=want[y*W+x]>>s&255;d+=abs((int)(got[y*W+x]>>s&255)-w);b+=abs((int)((pic[y*W+x]>>s&255)+(prev[y*W+x]>>s&255))/2-w);}all+=d;Hit t=trace(f-1+(g+1.f)/(count+1),(x+0.5f)/W,(y+0.5f)/H);
        // The road up to 1.2 m behind the car: where the second car is seen.
        float rear=speed*(f-1+(g+1.f)/(count+1));if(!t.car&&t.z<1e6f&&fabsf(t.at.x)<1.3f&&t.at.z<rear+0.6f&&t.at.z>rear-1.2f){e+=d;bl+=b;ne++;}}
      sum+=e/ne/3;blend+=bl/ne/3;sumAll+=all/(W*H*3.0);n++;
      if(!out.empty()&&f==frames-1){ppm(out+"-got"+std::to_string(g+1)+".ppm",got.data());ppm(out+"-want"+std::to_string(g+1)+".ppm",want.data());}}
    prev=pic;}
  if(layer){ID3D12InfoQueue*iq;if(SUCCEEDED(dev->QueryInterface(IID_PPV_ARGS(&iq)))){UINT64 k=iq->GetNumStoredMessages();printf("messages %llu\n",k);for(UINT64 i=0;i<k&&i<60;i++){SIZE_T l=0;iq->GetMessage(i,nullptr,&l);auto*mm=(D3D12_MESSAGE*)malloc(l);iq->GetMessage(i,mm,&l);if(mm->Severity<=D3D12_MESSAGE_SEVERITY_WARNING)printf("  [%d] %.260s\n",mm->Severity,mm->pDescription);}}}
  printf("GPU %.2f ms per real frame, least %.2f\n",ms/nms,least);
  printf("count %d speed %.2f lift %.1f cam %.3f: under the car %.2f (plain blend %.2f), whole picture %.2f, removed 0x%08X\n",count,speed,lift,camSpeed,sum/n,blend/n,sumAll/n,(unsigned)dev->GetDeviceRemovedReason());fflush(stdout);
  ExitProcess(0);
}

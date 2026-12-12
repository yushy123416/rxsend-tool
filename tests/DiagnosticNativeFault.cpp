#include <windows.h>
DWORD WINAPI Crash(void*) { *(volatile int*)0=42; return 0; }
extern "C" __declspec(dllexport) void __cdecl NativeCrashTest(){HANDLE t=CreateThread(0,0,Crash,0,0,0);WaitForSingleObject(t,INFINITE);}

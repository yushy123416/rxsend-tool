#include "../src/fullscreen/GameTarget.h"
#include <stdio.h>
int wmain(int argc,wchar_t** argv){
 if(argc!=2)return 2;
 HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,wcstoul(argv[1],nullptr,10));if(!process)return 2;
 bool allowed=IsAllowedGameProcess(process);CloseHandle(process);
 puts(allowed?"Verified x64 GMod":"Rejected target");return allowed?0:3;
}

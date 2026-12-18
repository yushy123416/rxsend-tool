using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using System.Threading;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace RxToolbox {
 internal static class NvidiaOverlayProtection {
  internal const string OriginalHash="e337b0db37fef702124c2ab2913d46157c249f7b58b7ca00ffc3d48f3adb5250";
  const string Pre9PatchHash="9d185ccac5c17f7e41d854007582447e876ef5989cc7e3546630314cc884b243";
  const string Pre8PatchHash="62a4928ebd94aa8925ad6dd657b7ac9db4ad0613039ab3d27e6b5d589cb01c56";
  const string Pre7PatchHash="aba869be8f7de40586da973cb1be2bd7f7ded8f80074bf07d1326764bab561f3";
  const string Pre6PatchHash="839a919b32eb00a8dcf7f93a7e86f37e3821153abd9aa97e7f2a63c160cf1f31";
  const string Pre5PatchHash="bc01ff0602d391813f930149d77cc0705a49d3b9bbc2d37653a9d269faf55eda";
  const string Pre4PatchHash="ffdc4232532ef7b0938c1c31a67ce858d8588dd5016ae2de9e88436167c489c4";
  const string Pre3PatchHash="654be3aa6aa78016d8d2a99bcfef8d38ddf94f553081dbc169d9494e3cf9aec8";
  const string Pre2PatchHash="77afc852331df7a8f79ea73f52d1771ac1cea1ef2a6a6c4e6b107f045effdf7b";
  const string PreviousPatchHash="b138530e48a2f8d7e7970e63bcd9b52706470bc96c7dde96e13bcf574251aa4b";
  const string BackupSuffix=".rxsend-original";
  static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);

  // Restrict writes by the elevated helper to the fixed, administrator-owned install directory.
  static string BundlePath(){
   string root;
   using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64))
   using(var key=hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion"))
    root=key==null?null:key.GetValue("ProgramFilesDir") as string;
   if(string.IsNullOrWhiteSpace(root)||!Path.IsPathRooted(root))throw new InvalidOperationException("无法定位 NVIDIA Overlay 系统安装目录。");
   return FindBundle(Path.Combine(root,@"NVIDIA Corporation\NVIDIA app\osc"));
  }
  internal static string FindBundle(string directory){
   string index=Path.Combine(directory,"index.html");
   if(!File.Exists(index))return null;
   CheckPath(index);
   var matches=Regex.Matches(File.ReadAllText(index),@"<script\b[^>]*?\s+src\s*=\s*[""'](?:\./)?(main(?:\.[a-z0-9_-]+)?\.js)[""']",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
   return matches.Count==1?Path.Combine(directory,matches[0].Groups[1].Value):null;
  }

  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct TrustFile {
   public uint size;
   [MarshalAs(UnmanagedType.LPWStr)] public string path;
   public IntPtr handle,subject;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct TrustData {
   public uint size;
   public IntPtr policy,sip;
   public uint ui,revocation,choice;
   public IntPtr file;
   public uint action;
   public IntPtr state,url;
   public uint flags,context;
   public IntPtr settings;
  }
  [DllImport("wintrust.dll",ExactSpelling=true)]
  static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref TrustData data);
  // Script signature verification needs an STA even when detection runs on the thread pool.
  static bool Trusted(string path,byte[] expected){
   if(Hash(expected)==OriginalHash)return true;
   if(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA)return VerifyScript(path,expected);
   bool valid=false;
   Exception error=null;
   var worker=new Thread(delegate(){
    try{valid=VerifyScript(path,expected);}
    catch(Exception ex){error=ex;}
   });
   worker.SetApartmentState(ApartmentState.STA);
   worker.Start();
   worker.Join();
   if(error!=null)throw new InvalidOperationException("无法验证 Overlay 签名。",error);
   return valid;
  }
  // Keep the same file locked for signature, publisher and content checks.
  static bool VerifyScript(string path,byte[] expected){
   using(var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(Hash(File.ReadAllBytes(path))!=Hash(expected))return false;
    var file=new TrustFile{size=(uint)Marshal.SizeOf(typeof(TrustFile)),path=path};
    var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    // WTD_UI_NONE, WTD_CHOICE_FILE, cache-only URL retrieval.
    var data=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,flags=0x1000,file=Marshal.AllocHGlobal((int)file.size)};
    try{
     Marshal.StructureToPtr(file,data.file,false);
     if(WinVerifyTrust(new IntPtr(-1),ref action,ref data)!=0)return false;
     using(var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(path)))
      return string.Equals(cert.GetNameInfo(X509NameType.SimpleName,false),"NVIDIA Corporation",StringComparison.OrdinalIgnoreCase);
    }finally{
     Marshal.DestroyStructure(data.file,typeof(TrustFile));
     Marshal.FreeHGlobal(data.file);
    }
   }
  }
  static void CheckPath(string path){
   if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Overlay 路径包含重解析点。");
   for(var dir=new DirectoryInfo(Path.GetDirectoryName(path));dir!=null;dir=dir.Parent)
    if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Overlay 路径包含重解析点。");
  }
  static string Hash(byte[] bytes){
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
  }
  static string ReplaceOnce(string source,string before,string after){
   int at=source.IndexOf(before,StringComparison.Ordinal);
   if(at<0||source.IndexOf(before,at+before.Length,StringComparison.Ordinal)>=0)
    throw new InvalidOperationException("Overlay 补丁定位失败: "+before.Substring(0,Math.Min(before.Length,100)));
   return source.Substring(0,at)+after+source.Substring(at+before.Length);
  }
  internal static byte[] BuildPatch(byte[] original){
   string js=Utf8.GetString(original);
   if(js.Contains("rxGmodPid("))throw new InvalidOperationException("Overlay 已包含会话保护代码。");
   // PPE can attach before any NvCamera process response. Accept the ShareServer app path too.
   const string guard=@"rxIsGmodPath(value){if(typeof value!==""string"")return false;const path=value.toLowerCase().replace(/\\/g,""/"");return /(?:^|\/)gmod(?:_win64)?\.exe$/.test(path)||/(?:^|\/)garrysmod\/(?:[^/]+\/)*hl2\.exe$/.test(path)}rxGmodPid(){if(this.igoConfig.GFNCefClient)return;const p=this.currentProcessInfo,f=this.currentFreestyleGameInfo,g=this.currentGFEGameInfo;if(p&&f&&p.procId===f.procId&&Number.isInteger(p.procId)&&p.procId>0&&this.rxIsGmodPath(p.procPath))return p.procId;if(g&&Number.isInteger(g.procId)&&g.procId>0&&this.rxIsGmodPath(g.drsName))return g.procId}rxForeignPid(pid){const owner=this.rxGmodPid();return void 0!==owner&&pid!==owner}";
   const string oldGuard="isPreviousSessionRunning(){return this.currentFreestyleGameInfo&&this.currentFreestyleGameInfo.cmsId}";
   js=ReplaceOnce(js,oldGuard,guard+oldGuard);

   // Device notifications do not carry the target for binding. Test the native reply.
   const string ready="St.nvCameraReady.deviceCreationCounter>0&&(this.logger.info(\"nvcamera ready notification received\"),this.isNvCameraReady=!0,this.gameFilterDisable.next(!1),this.photoModeDisable.next(!1),this.waitForChromaData().pipe((0,_.ZZ)(()=>this.queryFeatureSet(this.nvCameraRelaxedTimeout))).subscribe())";
   js=ReplaceOnce(js,"onNvCameraReady(St){this.statusOfCaptureEnhance&&("+ready+",this.getProcessInfo().pipe((0,a.p)(en=>!!en),",
    "onNvCameraReady(St){this.statusOfCaptureEnhance&&(this.getProcessInfo().pipe((0,a.p)(en=>!!en?.[st.procInfo]&&!this.rxForeignPid(en[st.procInfo].procId)),");
   const string bind="this.currentFreestyleGameInfo={procId:en[st.procInfo].procId,cmsId:void 0,drsName:void 0,drsProfileName:void 0,shortName:void 0,drsWhitelist:!1}";
   js=ReplaceOnce(js,bind,"this.currentFreestyleGameInfo=this.currentFreestyleGameInfo?.procId===en[st.procInfo].procId?this.currentFreestyleGameInfo:{procId:en[st.procInfo].procId,cmsId:void 0,drsName:void 0,drsProfileName:void 0,shortName:void 0,drsWhitelist:!1},this.rxGmodPid()&&this.currentGameChromaInfo&&this.currentGameChromaInfo.pid!==en[st.procInfo].procId&&(this.currentGameChromaInfo=void 0,this.chromaDBResult=void 0,this.chromaSessionId++),"+ready);
   js=ReplaceOnce(js,"this.currentGameSlots?(0,b.of)(!0):this.getProcessInfo().pipe((0,a.p)(St=>!!St),",
    "this.currentGameSlots?(0,b.of)(!0):this.getProcessInfo().pipe((0,a.p)(St=>!!St?.[st.procInfo]&&!this.rxForeignPid(St[st.procInfo].procId)),");
   js=ReplaceOnce(js,"St.pid===this.currentFreestyleGameInfo.procId&&!this.isPreviousSessionRunning()",
    "St.pid===this.currentFreestyleGameInfo?.procId&&(!this.isPreviousSessionRunning()||this.rxGmodPid()===St.pid)");

   // A foreign event must stop before either subscription updates application data.
   js=ReplaceOnce(js,"registerAppStartedEvent().subscribe(St=>{this.isAppStartedReceived=!0,this.logger.info(\"App Start Data: \",St)",
    "registerAppStartedEvent().subscribe(St=>{if(this.rxForeignPid(St?.appStarted?.pid))return;this.isAppStartedReceived=!0,this.logger.info(\"App Start Data: \",St)");
   js=ReplaceOnce(js,"getCmsData(){let St=!1;return this.shadowPlayService.registerAppStartedEvent().pipe(",
    "getCmsData(){let St=!1;return this.shadowPlayService.registerAppStartedEvent().pipe((0,a.p)(en=>!this.rxForeignPid(en?.appStarted?.pid)),");
   js=ReplaceOnce(js,"(0,b.of)(void 0):this.isPreviousSessionRunning()?(this.logger.info(\"not updating current app data\")",
    "(0,b.of)(void 0):this.isPreviousSessionRunning()&&!this.rxGmodPid()?(this.logger.info(\"not updating current app data\")");
   js=ReplaceOnce(js,"this.currentGameInfo&&this.currentGameInfo.drsWhitelist?(0,b.of)(void 0)",
    "this.currentGameInfo&&this.currentGameInfo.drsWhitelist?(0,b.of)(this.rxGmodPid()?{freestyleWhitelisted:!0}:void 0)");
   js=ReplaceOnce(js,"this.getFreestyleWhitelisted(en.appStarted.DRSAppName)",
    "this.getFreestyleWhitelisted(en.appStarted.DRSAppName).pipe((0,a.p)(()=>!this.rxForeignPid(en.appStarted.pid)&&this.currentGameInfo?.procId===en.appStarted.pid))");
   js=ReplaceOnce(js,"ae.T.Common.Nvcamera.ChromaDataNotification).pipe((0,r.M)(St=>{this.currentGameChromaInfo=",
    "ae.T.Common.Nvcamera.ChromaDataNotification).pipe((0,a.p)(St=>!this.rxForeignPid(St?.pid)),(0,r.M)(St=>{this.currentGameChromaInfo=");
   js=ReplaceOnce(js,"const en=St?.exitAppPID;if(this.logger.info(\"currentProcessInfo:\",this.currentProcessInfo),this.currentProcessInfo&&this.currentProcessInfo.procId!==en&&-1!==en)",
    "const en=St?.exitAppPID,rxOwner=this.rxGmodPid();if(this.logger.info(\"currentProcessInfo:\",this.currentProcessInfo),-1!==en&&(void 0!==rxOwner?rxOwner!==en:this.currentProcessInfo&&this.currentProcessInfo.procId!==en))");
   js=ReplaceOnce(js,"this.currentProcessInfo&&this.currentProcessInfo.procId===en&&(this.currentFreestyleGameInfo=void 0",
    "(this.currentProcessInfo?.procId===en&&!!this.currentProcessInfo||void 0!==rxOwner&&(rxOwner===en||-1===en))&&(this.currentFreestyleGameInfo=void 0");

   js=ReplaceOnce(js,"ae.pid===this.currentGameInfo.procId&&!this.nvCameraService.isPreviousSessionRunning()",
    "ae.pid===this.currentGameInfo.procId&&(!this.nvCameraService.isPreviousSessionRunning()||this.nvCameraService.rxGmodPid()===ae.pid)");
   js=ReplaceOnce(js,"(0,C.p)(ae=>!!ae?.appStarted),(0,D.ZZ)(ae=>(this.logger.info(\" App Start Data: \",ae),this.nvCameraService.isPreviousSessionRunning()?",
    "(0,C.p)(ae=>!!ae?.appStarted&&!this.nvCameraService.rxForeignPid(ae.appStarted.pid)),(0,D.ZZ)(ae=>(this.logger.info(\" App Start Data: \",ae),this.nvCameraService.isPreviousSessionRunning()&&!this.nvCameraService.rxGmodPid()?");
   js=ReplaceOnce(js,"getCmsData(){return this.shadowPlayService.registerAppStartedEvent().pipe((0,D.ZZ)(ae=>(this.logger.info(\"app notification:\",ae),ae.appStarted?this.nvCameraService.isPreviousSessionRunning()?",
    "getCmsData(){return this.shadowPlayService.registerAppStartedEvent().pipe((0,C.p)(ae=>!this.nvCameraService.rxForeignPid(ae?.appStarted?.pid)),(0,D.ZZ)(ae=>(this.logger.info(\"app notification:\",ae),ae.appStarted?this.nvCameraService.isPreviousSessionRunning()&&!this.nvCameraService.rxGmodPid()?");
   js=ReplaceOnce(js,"checkFreestyleWhitelisted(){return this.nvCameraService.getFreestyleWhitelisted(this.currentGameInfo.drsName).pipe(",
    "checkFreestyleWhitelisted(){const pid=this.currentGameInfo.procId;return this.nvCameraService.getFreestyleWhitelisted(this.currentGameInfo.drsName).pipe((0,C.p)(()=>this.currentGameInfo?.procId===pid&&!this.nvCameraService.rxForeignPid(pid)),");
   js=ReplaceOnce(js,"onGameAppExit(ae){this.logger.info(\" GameApp exit ProcessID:\",ae.exitAppPID)",
    "onGameAppExit(ae){if(-1!==ae.exitAppPID&&this.nvCameraService.rxForeignPid(ae.exitAppPID))return;this.logger.info(\" GameApp exit ProcessID:\",ae.exitAppPID)");
   js=ReplaceOnce(js,"ne&&ne.title?this.gameName=ne.title:this.ppeService.currentGameInfo&&(this.gameName=this.ppeService.currentGameInfo.drsProfileName)",
    "ne?.title&&!this.nvCameraService.rxForeignPid(ne.pid)?this.gameName=ne.title:!this.nvCameraService.rxForeignPid(this.ppeService.currentGameInfo?.procId)&&this.ppeService.currentGameInfo?this.gameName=this.ppeService.currentGameInfo.drsProfileName:this.nvCameraService.rxGmodPid()&&(this.gameName=\"Garry's Mod\")");
   // The filter page can show PPE controls independently of the legacy NvCamera list.
   js=ReplaceOnce(js,"setLanguageAndGetFilterList(){return this.localeService.localeChanged.pipe(",
    "setLanguageAndGetFilterList(){if(void 0!==this.rxGmodPid()&&this.currentUIMode===pe.O5.GameFilter&&this.featureSupportService.isPpeEnabled()&&!this.isNvCameraReady&&this.cachedFeaturesAvailable?.[se.O.Common.Nvcamera.FeaturesSupported.mods]===!1){this.logger.info(\"Skipping unavailable legacy filter list for GMod\");return(0,b.of)({filtersList:{filtersListArray:[]}})}return this.localeService.localeChanged.pipe(");
   // Wait for a confirmed game-only capture setting before polling GMod previews.
   js=ReplaceOnce(js,"this.getDesktopCaptureEnabled().pipe((0,C.s)(1)).subscribe(fe=>this.$dtCaptureEnabled.next(fe))",
    "this.getDesktopCaptureEnabled().pipe((0,C.s)(1)).subscribe(fe=>{if(!this.rxDesktopCaptureChanged){this.rxDesktopCaptureEnabled=fe;this.$dtCaptureEnabled.next(fe)}})");
   js=ReplaceOnce(js,"getDTCaptureEnabledState(){return this.$dtCaptureEnabled.asObservable()}",
    "getDTCaptureEnabledState(){return this.$dtCaptureEnabled.asObservable()}rxGameOnlyPreviewAvailable(){return this.rxDesktopCaptureEnabled===!1}");
   js=ReplaceOnce(js,"this.logger.info(\"SetDesktopCaptureEnabled: \",Ae),this.$dtCaptureEnabled.next(fe)",
    "this.logger.info(\"SetDesktopCaptureEnabled: \",Ae),0===Ae?._return_code&&(this.rxDesktopCaptureChanged=!0,this.rxDesktopCaptureEnabled=fe),this.$dtCaptureEnabled.next(fe)");
   // Freestyle polls once a second. Keep the backoff for failures in game-only mode.
   js=ReplaceOnce(js,"0===It||this.previewInProgress||(this.previewInProgress=!0,this.triggerPreview(",
    "const rxPid=this.rxGmodPid();if(void 0!==rxPid&&0!==It&&!this.previewInProgress){if(!this.shadowPlayService.rxGameOnlyPreviewAvailable()){if(!this.rxDesktopPreviewPaused)this.logger.info(\"Pausing GMod filter previews while game-only capture is unconfirmed\");this.rxDesktopPreviewPaused=!0;return}this.rxDesktopPreviewPaused=!1;if(this.rxPreviewRetry?.pid===rxPid&&performance.now()<this.rxPreviewRetry.after)return}0===It||this.previewInProgress||(this.previewInProgress=!0,this.triggerPreview(");
   js=ReplaceOnce(js,"this.logger.info(\"Error in capturing screenshot for preview\"),this.previewInProgress=!1",
    "this.logger.info(\"Error in capturing screenshot for preview\"),this.previewInProgress=!1,void 0!==rxPid&&this.rxGmodPid()===rxPid&&(this.rxPreviewRetry={pid:rxPid,after:performance.now()+3e4},this.logger.info(\"Backing off GMod Freestyle previews after capture failure\"))");
   // Collapse rapid display changes into one reopen. A newer interactive open owns the window.
   js=ReplaceOnce(js,"openSelectedOSC(fe=null,re={}){if(this.showUI$.value)return",
    "openSelectedOSC(fe=null,re={}){if(this.showUI$.value&&!this.openWithInput&&!this.igoConfig.GFNCefClient){this.rxCancelDisplayReopen();this.rxInteractiveOpenAt=performance.now()}if(this.showUI$.value)return");
   // A late game-entry event can arrive immediately after a successful keyboard open.
   js=ReplaceOnce(js,"if(this.openWithInput){if(!(this.dialog.openDialogs.length>0))return this.logger.info(\"Interactive ui is up during FS transition, closing it\")",
    "if(this.openWithInput){if(!this.igoConfig.GFNCefClient&&!this.inDesktopMode&&performance.now()-this.rxInteractiveOpenAt<1e3){this.logger.info(\"Preserving OSC opened during game entry\"),this.rxScheduleDisplayReopen(!0);return}if(!(this.dialog.openDialogs.length>0))return this.logger.info(\"Interactive ui is up during FS transition, closing it\")");
   // Chromium's painting flag can outlive the native surface used to open the new panel.
   js=ReplaceOnce(js,"this.paintingAllowed=!0),this.transitioning=!1)}windowEvent(fe)",
    "this.paintingAllowed=!0),this.transitioning=!1,this.rxRefreshGmodPainting())}rxGmodAppInFocus(){const app=this.appInFocus,path=app?.DRSAppName;if(this.igoConfig.GFNCefClient||typeof path!==\"string\")return;const normalized=path.toLowerCase().replace(/\\\\/g,\"/\");if(/(?:^|\\/)gmod(?:_win64)?\\.exe$/.test(normalized)||/(?:^|\\/)garrysmod\\/(?:[^/]+\\/)*hl2\\.exe$/.test(normalized))return app}rxRefreshGmodPainting(){const app=this.rxGmodAppInFocus();if(!app||!this.openWithInput||this.inDesktopMode)return;requestAnimationFrame(()=>{if(this.appInFocus!==app||!this.openWithInput||this.inDesktopMode||this.transitioning)return;this.logger.info(\"Refreshing native painting for GMod Overlay\"),this.bridgeService.executeCommand(Q.T.Share.Osc.SetPainting,{enablePainting:!0}).subscribe(),this.triggerForcedDisplayRectUpdate()})}windowEvent(fe)");
   // An open sent while the previous desktop surface is active can miss game input redirection.
   js=ReplaceOnce(js,"this.currentDisplayMode=fe,this.inDesktopMode=!fe.fullscreen,this.inDesktopMode&&(fe.hdrMode=!1)",
    "const rxGame=this.inDesktopMode===!0&&fe.fullscreen&&this.openWithInput&&this.rxGmodAppInFocus();this.currentDisplayMode=fe,this.inDesktopMode=!fe.fullscreen,rxGame&&this.rxScheduleDisplayReopen(!0,rxGame),this.inDesktopMode&&(fe.hdrMode=!1)");
   const string transition="this.doCloseWindow(),setTimeout(()=>{this.logger.info(\"Reopening OSC after state change\"),this.doOpenWindow(this.openWithInput).subscribe(()=>{this.inDesktopMode&&this.ngZone.run(()=>{this.logger.info(\"Refreshing ui on switching to DT mode\")})}),this.currentDesktopMode$.next(this.inDesktopMode?\"desktop\":\"fullscreen\")},1e3)";
   js=ReplaceOnce(js,transition,
    "this.igoConfig.GFNCefClient?("+transition+"):this.rxScheduleDisplayReopen()");
   js=ReplaceOnce(js,"transitionDisplayFullscreen(){if(!(this.openNoInput<=0)||this.openWithInput)",
    "rxCancelDisplayReopen(){if(void 0===this.rxDisplayReopenTimer)return;clearTimeout(this.rxDisplayReopenTimer),this.rxDisplayReopenTimer=void 0,this.currentDesktopMode$.next(this.inDesktopMode?\"desktop\":\"fullscreen\")}rxScheduleDisplayReopen(keepInteractive=!1,game){void 0===this.rxDisplayReopenTimer?keepInteractive||this.doCloseWindow():clearTimeout(this.rxDisplayReopenTimer),this.rxDisplayReopenTimer=setTimeout(()=>{this.rxDisplayReopenTimer=void 0,this.currentDesktopMode$.next(this.inDesktopMode?\"desktop\":\"fullscreen\");if(this.transitioning||keepInteractive&&(!this.openWithInput||this.inDesktopMode)||game&&game!==this.appInFocus||!this.openWithInput&&!this.isInteractivePersistentModeOpen&&this.openNoInput<=0)return;this.logger.info(\"Reopening OSC after display settles\"),this.doOpenWindow(this.openWithInput||this.isInteractivePersistentModeOpen).subscribe(()=>{this.inDesktopMode&&this.ngZone.run(()=>{this.logger.info(\"Refreshing ui on switching to DT mode\")}),game&&this.rxRefreshGmodPainting()})},1e3)}transitionDisplayFullscreen(){if(!(this.openNoInput<=0)||this.openWithInput)");
   // Keep this candidate on the installed pre9 behavior; close an idle GMod surface immediately.
   js=ReplaceOnce(js,"closeOSC(fe){if(this.logger.info(\"closeOSC\"),this.openWithInput&&!this.transitioning){",
    "closeOSC(fe){const rxFastClose=!!this.rxGmodAppInFocus();if(this.logger.info(\"closeOSC\"),this.openWithInput&&!this.transitioning){if(rxFastClose)this.rxCancelDisplayReopen();");
   const string delayedClose="(this.logger.info(\"Close OSC\"),this.doOpenWindow(!1,!0).subscribe(),setTimeout(()=>{0===this.openNoInput&&!this.openWithInput&&this.doCloseWindow(fe)},1e3))";
   js=ReplaceOnce(js,delayedClose,
    "(this.logger.info(\"Close OSC\"),rxFastClose?(this.logger.info(\"RXNV pre11 immediate GMod native close\"),this.doCloseWindow(fe)):(this.doOpenWindow(!1,!0).subscribe(),setTimeout(()=>{0===this.openNoInput&&!this.openWithInput&&this.doCloseWindow(fe)},1e3)))");
   return Utf8.GetBytes(js);
  }

  // Authenticode uses the .js extension to select its signature provider.
  static string BackupPath(string path){
   string legacy=path+BackupSuffix;
   return File.Exists(legacy+".js")||!File.Exists(legacy)?legacy+".js":legacy;
  }
  internal enum PatchState { Unavailable, Supported, Installed, UpgradeAvailable }
  internal static bool HasBackup {
   get{string path=BundlePath();return path!=null&&File.Exists(BackupPath(path));}
  }
  internal static PatchState Status(){return Inspect(BundlePath());}
  internal static PatchState Inspect(string path){
   if(!File.Exists(path))return PatchState.Unavailable;
   CheckPath(path);
   string backup=BackupPath(path);
   var current=File.ReadAllBytes(path);
   if(File.Exists(backup)){
    CheckPath(backup);
    var original=File.ReadAllBytes(backup);
    if(IsPatched(backup,original,current))return PatchState.Installed;
    if(IsPreviousPatch(original,current))return PatchState.UpgradeAvailable;
   }
   if(!Trusted(path,current))return PatchState.Unavailable;
   try{BuildPatch(current);return PatchState.Supported;}
   catch(InvalidOperationException){return PatchState.Unavailable;}
   catch(DecoderFallbackException){return PatchState.Unavailable;}
  }
  static bool IsPatched(string backup,byte[] original,byte[] current){
   // Restore only if replaying every edit reproduces the installed file byte for byte.
   try{return Hash(BuildPatch(original))==Hash(current)&&Trusted(backup,original);}
   catch(InvalidOperationException){return false;}
   catch(DecoderFallbackException){return false;}
  }
  static bool IsPreviousPatch(byte[] original,byte[] current){
   var hash=Hash(current);
    return Hash(original)==OriginalHash&&(hash==PreviousPatchHash||hash==Pre2PatchHash||hash==Pre3PatchHash||hash==Pre4PatchHash||hash==Pre5PatchHash||hash==Pre6PatchHash||hash==Pre7PatchHash||hash==Pre8PatchHash||hash==Pre9PatchHash);
  }
  internal static string Change(bool restore){
   string path=BundlePath();
   if(!File.Exists(path))throw new InvalidOperationException("未找到唯一的 Overlay 主脚本。");
   return ChangeBundle(path,restore);
  }
  internal static string ChangeBundle(string path,bool restore){
   string backup=BackupPath(path);
   CheckPath(path);
   if(File.Exists(backup))CheckPath(backup);
   var current=File.ReadAllBytes(path);
   if(restore){
    if(!File.Exists(backup))throw new InvalidOperationException("没有可用的 Overlay 原文件备份。");
    var original=File.ReadAllBytes(backup);
    if(!IsPatched(backup,original,current)&&!IsPreviousPatch(original,current))throw new InvalidOperationException("当前文件与本工具补丁不匹配，已保留备份。");
    ReplaceFile(path,current,original,null);
    File.Delete(backup);
    return "已还原 NVIDIA Overlay 原文件。请关闭再开启游戏内覆盖。";
   }
   if(File.Exists(backup)){
    var original=File.ReadAllBytes(backup);
    if(IsPreviousPatch(original,current)){
     ReplaceFile(path,current,BuildPatch(original),null);
     return "已更新 GMod 会话保护，原备份已保留。请完整重启 NVIDIA Overlay。";
    }
   }
   if(!Trusted(path,current))throw new InvalidOperationException("无法验证 NVIDIA 原始脚本签名，未修改文件。");
   var next=BuildPatch(current);
   // An NVIDIA update can replace the script while leaving our previous backup behind.
   if(File.Exists(backup))File.Move(backup,backup+"."+Guid.NewGuid().ToString("N"));
   ReplaceFile(path,current,next,path+BackupSuffix+".js");
   return "已安装 GMod 会话保护。请关闭再开启 NVIDIA 游戏内覆盖，再启动 GMod 验证。";
  }
  static void ReplaceFile(string path,byte[] expected,byte[] next,string backup){
   string temp=path+".rxsend-"+Guid.NewGuid().ToString("N")+".tmp";
   try{
    using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     stream.Write(next,0,next.Length);
     stream.Flush(true);
    }
    if(Hash(File.ReadAllBytes(path))!=Hash(expected))throw new InvalidOperationException("Overlay 文件在操作期间发生变化。");
    File.Replace(temp,path,backup);
    if(Hash(File.ReadAllBytes(path))!=Hash(next))throw new IOException("Overlay 文件写入后校验失败。");
   }finally{
    if(File.Exists(temp))File.Delete(temp);
   }
  }
 }
}

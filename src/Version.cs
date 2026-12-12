namespace RxToolbox {
 internal static class AppVersion {
  internal const string ReleaseNumber="1.1.0";
  internal const string Suffix="";
  internal const string Number=ReleaseNumber+".0";
  internal const string Display=ReleaseNumber+Suffix;
  internal static readonly bool IsPrerelease=Suffix!="";
 }
}

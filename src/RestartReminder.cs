using System;
using System.Collections.Generic;
using System.Linq;

namespace RxToolbox {
 internal sealed class RestartReminder {
  internal const int LeadSeconds=60;
  readonly ServerEntry exchangeServer;
  readonly HashSet<ServerEntry> reminded=new HashSet<ServerEntry>();

  internal RestartReminder(IEnumerable<ServerEntry> servers){
   exchangeServer=servers.FirstOrDefault(IsExchangeServer);
  }

  internal bool ShouldNotify(ServerEntry server,bool enabled){
   var round=server.Round;
   if(server==exchangeServer||round==null||round.Stale)return false;
   if(round.Data.rounds_left>0){
    reminded.Remove(server);
    return false;
   }
   if(!enabled||round.Data.rounds_left!=0)return false;
   int remaining=round.Remaining(0);
   return remaining>0&&remaining<=LeadSeconds&&!IsExchangeServer(server)&&reminded.Add(server);
  }

  internal static bool IsDue(ServerEntry server){var round=server.Round;return !IsExchangeServer(server)&&round!=null&&!round.Stale&&round.Data.rounds_left==0&&round.Remaining(0)>0&&round.Remaining(0)<=LeadSeconds;}
  static bool IsExchangeServer(ServerEntry server){
   return string.Equals(server.ShortName.Trim(),"兑换服",StringComparison.Ordinal);
  }
 }
}

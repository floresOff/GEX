using System;
using System.IO;
using System.Text;
using Gex.Universe;
using UnityEngine;

namespace Gex
{
    // Optional, portable world snapshots produced by Tools/SimCheck. Archives never
    // replace a pilot's manual or automatic slot. Each fork has its own F5/F9 pair.
    public sealed partial class SokolDemo
    {
        public string[] archiveFiles {get; private set;}=Array.Empty<string>();
        string experiment="";
        public bool Observing=>experiment.Length>0;

        public void FindArchives()
        {
            string root=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Worlds");
            try
            {
                archiveFiles=Directory.Exists(root)?Directory.GetFiles(root,"*.gex"):Array.Empty<string>();
                Array.Sort(archiveFiles,StringComparer.Ordinal);
            }
            catch(IOException) {archiveFiles=Array.Empty<string>();}
            catch(UnauthorizedAccessException) {archiveFiles=Array.Empty<string>();}
        }

        public static World ReadArchive(string file)
        {
            var info=new FileInfo(file);
            if(info.Length<=0 || info.Length>96L*1024*1024)throw new InvalidDataException("Неверный размер снимка");
            var snapshot=JsonUtility.FromJson<World>(File.ReadAllText(file,Encoding.UTF8));
            snapshot?.UpgradeInstitutions();
            if(snapshot==null || snapshot.version!=World.Format || snapshot.dock<0 || snapshot.pilot==null)
                throw new InvalidDataException("Снимок несовместим с этой версией");
            snapshot.Validate();
            return snapshot;
        }
        public bool InspectArchive(int index)
        {
            if((uint)index>=archiveFiles.Length)return false;
            try
            {
                var file=archiveFiles[index];
                var snapshot=ReadArchive(file);
                if(!Application.isBatchMode && !Application.isEditor && !Observing && activeSession &&
                    world.pilot!=null && world.tick!=0)
                {
                    bool back=enrolling;
                    enrolling=false;
                    bool saved=Store(true);
                    enrolling=back;
                    if(!saved){Report("Не удалось сохранить текущую игру");return false;}
                }
                if(atAcademy)CloseBay();
                var port=snapshot.sites[snapshot.dock];
                var model=new FlightModel {world=snapshot,sector=port.sector,visited=1<<port.sector,
                    position=snapshot.Flagship.pos.Vector(),attitude=Quaternion.LookRotation(snapshot.Flagship.facing.Vector()),
                    target=Destination.For(port)};
                experiment="case-"+snapshot.seed+"-"+snapshot.tick;
                ReplaceSession(snapshot,model,false,0);
                hud.CloseArchive();
                rate=0;
                if(file.EndsWith("-battle.gex",StringComparison.OrdinalIgnoreCase))
                {
                    var war=snapshot.wars.Find(w=>w.Active && w.lastClash==snapshot.tick);
                    if(war!=null)hud.OpenWar(war.id);else hud.OpenHistory(1);
                }
                else if(file.EndsWith("-convoy.gex",StringComparison.OrdinalIgnoreCase))hud.OpenFlights(1);
                else if(file.EndsWith("-rights.gex",StringComparison.OrdinalIgnoreCase) ||
                        file.EndsWith("-border.gex",StringComparison.OrdinalIgnoreCase))
                {
                    bool license=file.EndsWith("-rights.gex",StringComparison.OrdinalIgnoreCase);
                    var war=snapshot.wars.FindLast(w=>w.result==Settlement.Success &&
                        (license?w.claim==Claim.Mining && w.unitsMined>0:w.claim==Claim.Territory || w.claim==Claim.Liberation));
                    if(war!=null)hud.OpenWar(war.id);else hud.OpenHistory(1);
                }
                else if(file.EndsWith("-company.gex",StringComparison.OrdinalIgnoreCase))hud.OpenDelegation();
                else if(!hud.OpenIntelligenceCase(file))hud.OpenHistory(3);
                return true;
            }
            catch(Exception e)
            {
                Report("Архив не открыт · "+e.Message);
                return false;
            }
        }
        public void ReturnToCampaign()
        {
            if(!Observing)return;
            string previous=experiment;
            experiment="";
            if(Campaign.TryRead(Slot(true),out var saved,out string status))
            {
                hud.CloseArchive();
                ReplaceSession(saved.world,saved.flight,saved.cockpit,saved.fraction,saved.disabled,saved.pendingBerth-1,saved.profiles);
            }
            else if(!File.Exists(Slot(true)) && !File.Exists(Slot(true)+".bak"))
            {
                hud.CloseArchive();
                var blank=World.Found();
                ReplaceSession(blank,new FlightModel {world=blank},false,0);
                Enroll(false);
            }
            else {experiment=previous;Report(status);}
        }
    }
}

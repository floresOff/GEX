using System;
using System.Linq;
using static Gex.Universe.Goods;
using System.Text.Json;

namespace Gex.Universe
{
    public sealed partial class World
    {
        internal static void NeuralTests()
        {
            void Check(bool test,string label){if(!test)throw new Exception("Advice: "+label);}
            var w=Found(902);
            int to=0,from=Atlas.Links[to][0],host=w.rulers[to],foreign=(host+1)%Atlas.Nations,third=(host+2)%Atlas.Nations;
            var carrier=w.ActiveShips.First(v=>v.owner==foreign && v.Plan.duty==Duty.Trade);
            // Isolated input stream. Nothing can be learned before the full
            // prediction window closes. Losing one of two sensors censors its label.
            var flight=new Vessel {id=carrier.id,owner=foreign,hull=carrier.hull,sector=to,load=7,goods=Engine,goal=from};
            w.tick=2;w.Contact(flight,from);
            Check(w.Signal(third,foreign,from,to)==null && w.Signal(Player,foreign,from,to)==null,"no visibility without a sensor");
            var gate=Atlas.Gate(to,from);
            w.beacons.Add(new Beacon {id=1,sector=to,pos=gate});
            w.beacons.Add(new Beacon {id=2,sector=to,pos=new Place(0,2000,0)});
            w.ResetVisibility();
            w.Contact(flight,from);
            var view=w.Signal(Player,foreign,from,to);
            var control=w.Signal(host,foreign,from,to);
            w.tick=Window;w.ReviewSignals();
            int prediction=control.predicted;
            var inputs=control.x.ToArray();
            w.tick+=2;w.Contact(flight,from);
            Check(view.watches==0 && view.loads==2 && control.predicted==prediction && inputs.SequenceEqual(control.x),
                "prediction frozen, no future feature");
            w.beacons.RemoveAt(0);w.ResetVisibility();
            w.Contact(flight,from);
            Check(view.coverage==0 && !w.Tracking(view) && view.loads==2,"sensor removed while another remains in sector");
            w.tick=Window*2;w.ReviewSignals();
            Check(w.networks[Player].learned==0 && w.networks[host].learned==1 && control.positives==1 &&
                control.before==prediction && control.results[1]==1 && control.values[1]==2*flight.load*w.ticker[Engine],"partial window is censored");
            w.tick+=Window;w.ReviewSignals();
            Check(control.lastOutcome==0 && control.results[2]==-1 && control.watches==2 && control.positives==1 && w.networks[foreign].samples==0,
                "empty window is a label, foreign weights private");
            var block=new Cordon {owner=host,victim=foreign,from=from,to=to,expires=w.tick+200,pos=gate};
            w.hazards.Add(block);w.ledger.minefields++;
            w.CrossCordon(flight,from);
            Check(w.hazards.Count==1 && !w.Armed(block) && w.ledger.detonations==0,"no harm at peace");
            var conflict=new War{attacker=host,defender=foreign};
            w.StandDownCordon(conflict);
            Check(w.ledger.disarmed==1 && w.hazards.Count==0,"ceasefire neutralises every mine");

            w=Graduate("Ада Рид","Север",0,0,1,77733);
            long money=w.TotalMoney();
            w.Advance(2*Day);
            w.Validate();
            Check(w.ledger.relaysPlaced>0 && w.ledger.used[Survey]>=w.ledger.relaysPlaced+w.ledger.minefields+w.ledger.spectrometers && w.networks[Player].samples==0 &&
                w.ledger.used[Missile]>=2*w.ledger.minefields && w.channels.Count>0 && w.Cash==750 &&
                w.TotalMoney()==money && w.forces.Count==0 && w.Flagship.trips==0,"in-world deployment and player sovereignty");
            Check(w.satellites.Count>0 && w.satellites.All(r=>w.ships[r.craft].owner==r.owner && r.placed>0 &&
                w.ships[r.craft].Plan.duty!=Duty.Escort) && w.beacons.Count==0 && w.surveyRack==1,"physical mineral probes");
            Check(w.nations.All(n=>w.Adviser(n.id,Forecast.Voyage).learned>0 && w.networks[n.id].learned>0 &&
                w.Adviser(n.id,Forecast.Career).learned>0 && w.Adviser(n.id,Forecast.Factory).learned>0),"all six governments use models");
            foreach(var kind in Enum.GetValues<Forecast>())
                Check(Model(kind).Length==417 && Model(kind).Distinct().Count()>9,"nontrivial trained weights for "+kind);
            var copy=JsonSerializer.Deserialize<World>(JsonSerializer.Serialize(w,HistoryStudy.Fields),HistoryStudy.Fields);
            w.Advance(80);copy.Advance(80);copy.Validate();w.Validate();
            Check(JsonSerializer.Serialize(w,HistoryStudy.Fields)==JsonSerializer.Serialize(copy,HistoryStudy.Fields),"bitwise prediction continuation");
            // A replacement body is reported only to owners whose instruments cover it.
            var Geo=w.satellites.First();
            var point=w.fields.First(d=>d.band==Geo.band);
            point.pos=Geo.pos;point.spotted=0;point.reserve=1;
            int renewed=w.ledger.renewals;
            w.SampleNewPocket(point);
            Check(point.Known(Geo.owner) && !point.Known(Player) && w.ledger.renewals>renewed,"owner-only remote detection");
            int known=point.spotted;
            w.SampleNewPocket(point);
            Check(known==point.spotted,"no duplicate report");
            Geo.expires=w.tick;point.spotted=0;
            w.CheckSamples();w.SampleNewPocket(point);
            Check(!w.satellites.Contains(Geo) && !point.Known(Geo.owner),"expired instrument removed");
            Console.WriteLine($"NEURAL {w.ledger.relaysPlaced} gate and {w.satellites.Count} mineral probes, {w.channels.Count} lanes, {w.networks.Sum(n=>n.learned)} labels, {w.nations.Sum(n=>w.Adviser(n.id,Forecast.Voyage).changes)} destinations reranked, censoring, truce and private weights OK");
        }
    }
}

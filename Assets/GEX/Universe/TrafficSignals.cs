using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    // One observer, one carrier nationality and one incoming gate. No route queue,
    // future manifest or station's hidden inventory is supplied to the forecaster.
    [Serializable]
    public sealed class Flow
    {
        public int observer, actor, from, to, start, coverage, last, lastLoad, lastRich, interval, jitter;
        public int contacts, loads, valuable, worth, convoy, cargo=-1, nextPort=-1, recentPrice, unitPrice, first;
        public int prior, priorLoads, priorRich, estimatedValue, predicted, baseRate, recentRate, raw, before;
        public int watches, positives, hits, misses, falseAlarms, correctQuiet, reviewed, lastOutcome=-1;
        public int scanned, recorded, secured, sumVolume, biggest, seenGuard, lastCraft, quotedAt;
        public int[] windows=new int[World.Slots], found=new int[World.Slots],
            values=new int[World.Slots], forecasts=new int[World.Slots], moments=new int[World.Slots], results=new int[World.Slots];
        public int[] x=new int[TradeForecast.Inputs];
        public int Reliability=>Math.Min(100,watches*4);
        public string Lane=>Atlas.Names[from]+" → "+Atlas.Names[to];
    }

    [Serializable]
    public sealed class Network
    {
        public int id, samples, positive, correct, alerts, learned, scans, deployments, next, recent;
        public int[] avoid=new int[Atlas.Count];
        public int confirmed, hidden, intercepted, mines, reports, lastDecision;
        public int prospectAt, geoProbes, readings, renewals;
        public int[] surveyed;
        public long consultations, changes;
        public string advice;
        public int[] weights=new int[TradeForecast.Hidden+1],residual=new int[TradeForecast.Hidden+1];
        public long squareError, fixedError, statisticalError, recentError;
    }

    [Serializable]
    public sealed class Listener
    {
        public int owner, sector, from, placed, expires, craft, contacts, id, seen;
        public Place pos;
    }

    public sealed partial class World
    {
        public const int Window=50, Slots=Day/Window, RichLoad=600;
        public List<Flow> channels=new List<Flow>();
        public List<Listener> relays=new List<Listener>();
        public Network[] networks=OpenNetworks();
        [NonSerialized] Dictionary<int,Flow> signalBook;
        [NonSerialized] int[] visibility;
        [NonSerialized] int visibleRevision,relayRevision=1;
        [NonSerialized] public Action<Flow,bool> observed;
        static Network[] OpenNetworks()
        {
            var a=new Network[Player+1];
            for(int i=0;i<a.Length;i++)a[i]=new Network{id=i};
            return a;
        }
        public bool CoveredBy(int owner,int sector)
        {
            if(owner==rulers[sector])return true;
            foreach(var relay in relays)if(relay.sector==sector && relay.owner==owner && relay.expires>tick)return true;
            if(owner==Player)foreach(var b in beacons)if(b.sector==sector)return true;
            return false;
        }
        void CacheCoverage()
        {
            if(visibility==null)visibility=new int[Atlas.Count];
            for(int s=0;s<Atlas.Count;s++)visibility[s]=1<<rulers[s];
            foreach(var relay in relays)if(relay.expires>tick)visibility[relay.sector]|=1<<relay.owner;
            foreach(var b in beacons)visibility[b.sector]|=1<<Player;
            visibleRevision=relayRevision;
        }
        bool Sees(int owner,int from,int to)
        {
            if(owner==rulers[to])return true;
            if(owner!=Player)
            {
                if((visibility[to]&(1<<owner))==0)return false;
                foreach(var b in relays)if(b.owner==owner && b.sector==to && b.from==from && b.expires>tick)return true;
                return false;
            }
            foreach(var b in beacons)if(b.sector==to &&
                (Length2(b.pos-Atlas.Gate(to,from))<ProbeRange*ProbeRange ||
                 Atlas.RingEdge(from,to) && (Length2(b.pos-GreatRing.Point(to,0,1))<ProbeRange*ProbeRange ||
                 Length2(b.pos-GreatRing.Point(to,1,-1))<ProbeRange*ProbeRange)))return true;
            return false;
        }
        static int Key(int observer,int actor,int from,int to)=>((observer*(Player+1)+actor)*Atlas.Count+from)*Atlas.Count+to;
        void OpenSignalBook()
        {
            signalBook=new Dictionary<int,Flow>();
            foreach(var f in channels)signalBook.Add(Key(f.observer,f.actor,f.from,f.to),f);
        }
        public Flow Signal(int observer,int actor,int from,int to)
        {
            if(signalBook==null)OpenSignalBook();
            signalBook.TryGetValue(Key(observer,actor,from,to),out var f);return f;
        }
        void Contact(Vessel v,int from)
        {
            if(v.Plan.duty==Duty.Escort || v.id==personalShip)return;
            if(visibility==null || relayRevision!=visibleRevision)CacheCoverage();
            int mask=visibility[v.sector];
            for(int observer=0;observer<=Player;observer++)
            {
                if((mask&(1<<observer))==0 || !Sees(observer,from,v.sector))continue;
                int actor=v.owner;
                var f=Signal(observer,actor,from,v.sector);
                if(f==null)
                {
                    f=new Flow {observer=observer,actor=actor,from=from,to=v.sector,first=tick,start=tick};
                    channels.Add(f);signalBook.Add(Key(observer,actor,from,v.sector),f);
                }
                f.contacts++;f.last=tick;f.scanned++;networks[observer].scans++;
                if(v.formed)f.convoy++;
                if(rulers[v.sector]!=observer && observer!=Player)
                    foreach(var b in relays)if(b.owner==observer && b.sector==v.sector && b.from==from){b.contacts++;break;}
                if(v.load==0 || v.goods<0)continue;
                f.loads++;f.recorded++;f.lastLoad=tick;f.sumVolume+=v.load;
                int quote=ticker[v.goods];
                int value=v.load*quote;
                if(f.cargo!=v.goods){f.recentPrice=quote;f.unitPrice=quote;}
                else f.recentPrice=(f.recentPrice*5+quote)/6;
                f.cargo=v.goods;f.quotedAt=tick;f.unitPrice=quote;
                f.estimatedValue=f.estimatedValue==0?value:(f.estimatedValue*5+value)/6;
                f.nextPort=v.goal;f.lastCraft=v.id;f.worth+=value;
                if(value<RichLoad)continue;
                if(observer!=Player && actor!=Player && observer!=actor)
                {
                    var r=Raid(CurrentWar(observer),observer);
                    if(r!=null && r.victim==actor && r.gate==from+1 && sites[r.site].sector==v.sector &&
                        tick>r.strikeAt && tick<=r.strikeAt+Window)
                    {r.windowMet=true;r.cargoSeen+=v.load;}
                }
                if(f.lastRich!=0)
                {
                    int delta=Math.Min(4*Day,tick-f.lastRich);
                    f.jitter=(3*f.jitter+Math.Abs(delta-f.interval))/4;
                    f.interval=f.interval==0?delta:(f.interval*3+delta)/4;
                }
                f.lastRich=tick;f.valuable++;f.secured++;
                if(v.formed)f.seenGuard++;
                f.biggest=Math.Max(f.biggest,value);
            }
        }

        static int Feature(int amount,int maximum)=>Clamp(amount*128/Math.Max(maximum,1),0,128);
        static int Bits(int value)
        {
            int bits=0;while(value!=0){bits+=value&1;value>>=1;}return bits;
        }
        void Signals(Flow f,int next)
        {
            var x=f.x;
            int samples=f.watches,valid=Math.Min(12,samples);
            x[0]=(f.positives+1)*128/(samples+6);
            x[1]=Feature(Bits(f.priorRich&15),Math.Min(4,samples));
            x[2]=Feature(Bits(f.priorRich&4095),valid);
            x[3]=Feature(Bits(f.priorRich>>12),Math.Min(12,samples-12));
            x[4]=Feature(Bits(f.prior&4095),valid);
            x[5]=Feature(f.scanned,6);
            x[6]=Feature(tick-f.last,Window*4);
            x[7]=f.lastRich==0?128:Feature(tick-f.lastRich,Day);
            x[8]=Feature(f.interval,Day);
            x[9]=f.lastRich==0?128:Feature(Math.Abs(tick-f.lastRich+Window/2-f.interval),Day/2);
            x[10]=(f.found[next]+1)*128/(f.windows[next]+6);
            x[11]=Feature(f.windows[next],10);
            x[12]=f.cargo<0?64:Feature(f.unitPrice,2*Price[f.cargo]);
            x[13]=f.cargo<0?64:Feature(ticker[f.cargo],2*f.recentPrice);
            x[14]=f.cargo<0?64:Feature(ticker[f.cargo],2*Price[f.cargo]);
            x[15]=Feature(f.estimatedValue,2500);
            x[16]=Feature(f.jitter,Day/2);
            x[17]=Feature(f.recorded,4);
            x[18]=Feature(Bits(f.priorLoads&4095),valid);
            x[19]=Atlas.RingEdge(f.from,f.to)?128:0;
            x[20]=Feature(f.valuable,Math.Max(1,f.contacts));
            x[21]=Feature(f.secured,3);
            x[22]=(f.priorRich&2048)>0?128:0;
            x[23]=Feature(samples,48);
            f.baseRate=(f.positives+1)*1000/(samples+6);
            f.recentRate=(Bits(f.priorRich&4095)+1)*1000/(valid+6);
        }

        // A forecast is frozen at the boundary. Its label comes only from the
        // subsequent fully observed window, including windows with zero traffic.
        void ReviewSignals()
        {
            CacheCoverage();
            int next=tick/Window%Slots,now=(next+Slots-1)%Slots;
            foreach(var f in channels)
            {
                bool full=f.coverage>0 && f.coverage==tick && Sees(f.observer,f.from,f.to);
                var net=networks[f.observer];
                if(full)
                {
                    bool hit=f.secured>0;
                    observed?.Invoke(f,hit);
                    int label=hit?1000:0;
                    net.samples++;
                    if(hit)net.positive++;
                    net.squareError+=(label-f.predicted)*(label-f.predicted);
                    net.fixedError+=(label-f.raw)*(label-f.raw);
                    net.statisticalError+=(label-f.baseRate)*(label-f.baseRate);
                    net.recentError+=(label-f.recentRate)*(label-f.recentRate);
                    if(f.predicted>=500){net.alerts++;if(hit){net.correct++;f.hits++;}else f.falseAlarms++;}
                    else if(hit)f.misses++;else f.correctQuiet++;
                    TradeForecast.Learn(f,net,hit);
                    net.recent=f.predicted;
                    if(f.observer!=Player && f.observer!=f.actor && nations[f.observer].campaign>0)
                    {
                        var raid=Raid(CurrentWar(f.observer),f.observer);
                        if(raid!=null && raid.victim==f.actor && raid.gate==f.from+1 &&
                            sites[raid.site].sector==f.to && raid.strikeAt+Window==tick)
                        {
                            raid.verified=true;
                            raid.windowMet=hit;raid.corridorTrips=f.secured;
                        }
                    }
                    f.results[now]=hit?1:-1;
                    f.lastOutcome=hit?1:0;f.before=f.predicted;f.reviewed=tick;
                    f.watches++;f.windows[now]++;if(hit){f.positives++;f.found[now]++;}
                    f.prior=((f.prior<<1)|(f.scanned>0?1:0))&0xffffff;
                    f.priorRich=((f.priorRich<<1)|(hit?1:0))&0xffffff;
                    f.priorLoads=((f.priorLoads<<1)|(f.recorded>0?1:0))&0xffffff;
                    f.values[now]=f.worth;f.moments[now]=tick;f.forecasts[now]=f.predicted;
                }
                if(Sees(f.observer,f.from,f.to))
                {
                    Signals(f,next);f.predicted=TradeForecast.Estimate(f,net);
                    f.coverage=tick+Window;
                }
                else f.coverage=0;
                f.scanned=f.recorded=f.secured=f.worth=0;
            }
        }
        void ResetVisibility()
        {
            relayRevision++;
            CacheCoverage();
            foreach(var f in channels)if(f.coverage>0 && !Sees(f.observer,f.from,f.to))f.coverage=0;
        }
        void VerifySignals()
        {
            Require(networks.Length==Player+1 && channels!=null && relays!=null,"observation network");
            foreach(var n in networks)Require(n.weights.Length==TradeForecast.Hidden+1 && n.residual.Length==n.weights.Length &&
                n.samples>=n.positive && n.correct<=n.alerts && n.id>=0 && networks[n.id]==n,"classifier");
            foreach(var f in channels)
                Require((uint)f.actor<=Player && (uint)f.observer<=Player && Atlas.Distance(f.from,f.to)==1 &&
                    f.valuable<=f.loads && f.loads<=f.contacts && f.watches>=f.positives && f.windows.Length==Slots &&
                    f.forecasts.Length==Slots && f.results.Length==Slots && f.x.Length==TradeForecast.Inputs && f.first<=f.last && f.last<=tick &&
                    (uint)f.predicted<=1000 && Signal(f.observer,f.actor,f.from,f.to)==f,"gate observation");
        }
    }
}

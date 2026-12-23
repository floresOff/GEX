using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using Gex.Universe;
using UnityEngine;

namespace Gex
{
    [Serializable]
    public sealed class Campaign
    {
        public World world;
        public FlightModel flight;
        public bool cockpit;
        public CockpitProfiles profiles=new();
        public float fraction;
        // Zero means no docking request, otherwise station ID + 1 (including station zero).
        public int pendingBerth, disabled;

        public void Validate()
        {
            if(world==null || flight==null || world.version!=World.Format ||
                (uint)flight.sector>=Atlas.Count || flight.sector!=world.Flagship.sector ||
                (uint)flight.target.sector>=Atlas.Count || !Enum.IsDefined(typeof(Landmark),flight.target.kind) ||
                !Enum.IsDefined(typeof(Guidance),flight.mode) || (flight.direction!=1 && flight.direction!=-1) ||
                !(flight.lane>=0 && flight.lane<=1) || !(fraction>=0 && fraction<1) ||
                !(flight.position.magnitude<=SectorNetwork.Radius+1) || !(flight.velocity.magnitude<3000) ||
                !(Quaternion.Dot(flight.attitude,flight.attitude)>.95f) || !(flight.target.point.magnitude<10000))
                throw new InvalidDataException("Состояние полёта повреждено");
            if(world.dock>=0 && (world.sites[world.dock].sector!=flight.sector ||
                (flight.position-world.sites[world.dock].pos.Vector()).magnitude>340))
                throw new InvalidDataException("Неверная стоянка корабля");
            var target=flight.target;
            if((target.IsGate && Array.IndexOf(Atlas.Links[target.sector],target.Other)<0) ||
                ((flight.mode==Guidance.Highway || flight.mode==Guidance.Joining) && !Atlas.OnRing(flight.sector)) ||
                (flight.approachRing && (flight.mode!=Guidance.Pilot || !Atlas.OnRing(target.sector))) ||
                (target.kind==Landmark.Facility && ((uint)target.id>=world.sites.Count || world.sites[target.id].sector!=target.sector)) ||
                (target.kind==Landmark.SurveyArea && ((uint)target.id>=world.bands.Count || world.bands[target.id].sector!=target.sector)) ||
                (target.kind==Landmark.Beacon && !world.beacons.Exists(b=>b.id==target.id && b.sector==target.sector)) ||
                (target.kind==Landmark.Resource && ((uint)target.id>=world.fields.Count || world.fields[target.id].sector!=target.sector)) ||
                (target.kind==Landmark.Ship && (uint)target.id>=world.ships.Count) ||
                pendingBerth<0 || pendingBerth>world.sites.Count ||
                (pendingBerth>0 && (!target.IsStation || world.dock>=0 || flight.mode!=Guidance.Pilot ||
                pendingBerth-1!=(target.kind==Landmark.Port?target.sector:target.id))))
                throw new InvalidDataException("Неверная цель навигации");
            world.Validate();
            profiles??=new CockpitProfiles();
            profiles.Validate(world);
            flight.world=world;
            flight.SetAirframe(world.Flagship.Plan);
        }

        static string Digest(string json)
        {
            using var hash=SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(json)));
        }

        public void Write(string file)
        {
            Validate();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
            string pending=file+".pending";
            string json=JsonUtility.ToJson(this);
            using(var stream=new FileStream(pending,FileMode.Create,FileAccess.Write,FileShare.None))
            {
                var bytes=Encoding.UTF8.GetBytes(Digest(json)+"\n"+json);
                stream.Write(bytes,0,bytes.Length);
                stream.Flush(true);
            }
            if(File.Exists(file)) File.Replace(pending,file,file+".bak");
            else File.Move(pending,file);
        }

        public static Campaign Read(string path)
        {
            string payload=File.ReadAllText(path,Encoding.UTF8);
            int separator=payload.IndexOf('\n');
            if(separator!=44) throw new InvalidDataException("Неизвестный формат сохранения");
            string json=payload.Substring(separator+1);
            if(Digest(json)!=payload.Substring(0,separator))
                throw new InvalidDataException("Сохранение повреждено");
            var snapshot=JsonUtility.FromJson<Campaign>(json);
            if(snapshot==null) throw new InvalidDataException("Пустое сохранение");
            snapshot.world?.UpgradeInstitutions();
            snapshot.Validate();
            return snapshot;
        }

        public static bool TryRead(string file,out Campaign state,out string status)
        {
            state=null; status="Нет сохранения";
            foreach(string path in new[]{file,file+".bak"})
            {
                if(!File.Exists(path)) continue;
                try
                {
                    state=Read(path);
                    status=path==file ? "Игра загружена" : "Восстановлена резервная копия";
                    return true;
                }
                catch(Exception e) { status="Ошибка чтения · "+e.Message; }
            }
            return false;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal readonly struct WorldSlotInfo
    {
        internal readonly int Id;
        internal readonly string Key;
        internal readonly ExpeditionSave State;
        internal readonly DateTime UpdatedUtc;
        internal readonly bool Occupied,Imported;
        internal WorldSlotInfo(int id,string key,ExpeditionSave state,DateTime updated,bool occupied,bool imported)
        { Id=id;Key=key;State=state;UpdatedUtc=updated;Occupied=occupied;Imported=imported; }
    }

    internal static partial class SaveDisk
    {
        internal const int SlotCount=5;
        internal static string SlotTestDirectory;
        static string StorageRoot=>TestMode
            ? (string.IsNullOrEmpty(SlotTestDirectory)?Path.Combine(Application.temporaryCachePath,"PlayerCheck"):SlotTestDirectory)
            : Application.persistentDataPath;
        static string SlotsRoot=>Path.Combine(StorageRoot,"world-slots-v1");
        const string CheckpointName="checkpoint.json", IdentityName="world-id", ImportedName="imported-legacy";
        static bool ValidSlot(int id)=>id>=1 && id<=SlotCount;
        static string SlotPath(int id)=>Path.Combine(SlotsRoot,"slot-"+id.ToString("00"));
        static bool FileError(Exception error)=>error is IOException || error is UnauthorizedAccessException || error is ArgumentException;
        static bool Reparse(string path)=>(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;

        static void RemoveStage(string path,string parent,string prefix)
        {
            if(string.IsNullOrEmpty(path) || !Directory.Exists(path))return;
            try {
                string full=Path.GetFullPath(path);
                if(Path.GetDirectoryName(full)!=Path.GetFullPath(parent) || !Path.GetFileName(full).StartsWith(prefix,StringComparison.Ordinal) || Reparse(full))return;
                Directory.Delete(full,true);
            }
            catch(Exception e) when(FileError(e)){Debug.LogWarning("Sector 17 slots: "+e.Message);}
        }

        static bool EnsureSlots()
        {
            if(Directory.Exists(SlotsRoot))return true;
            const string stagingPrefix=".slots-init-";
            string staging=null;
            try {
                Directory.CreateDirectory(StorageRoot);
                staging=Path.Combine(StorageRoot,stagingPrefix+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                var latest=new List<(string path,DateTime updated)>();
                var seen=new HashSet<int>();
                var candidates=new DirectoryInfo(StorageRoot).GetFiles("expedition-*.json*");
                Array.Sort(candidates,(a,b)=>{int byTime=b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc);return byTime!=0?byTime:string.CompareOrdinal(a.Name,b.Name);});
                foreach(var candidate in candidates){
                    var name=candidate.Name;
                    if(!name.EndsWith(".json",StringComparison.Ordinal) && !name.EndsWith(".json.bak",StringComparison.Ordinal))continue;
                    string digits=name.Substring(11).Split('.')[0];
                    if(!int.TryParse(digits,out int seed) || !seen.Add(seed))continue;
                    string primary=PathFor(seed);
                    string valid=TryRead(primary,seed)!=null?primary:TryRead(primary+".bak",seed)!=null?primary+".bak":null;
                    if(valid!=null)latest.Add((valid,File.GetLastWriteTimeUtc(valid)));
                }
                latest.Sort((a,b)=>{int byTime=b.updated.CompareTo(a.updated);return byTime!=0?byTime:string.CompareOrdinal(a.path,b.path);});
                for(int i=0;i<latest.Count && i<SlotCount;i++){
                    string folder=Path.Combine(staging,"slot-"+(i+1).ToString("00"));
                    Directory.CreateDirectory(folder);
                    string file=Path.Combine(folder,CheckpointName);
                    File.Copy(latest[i].path,file);
                    File.SetLastWriteTimeUtc(file,latest[i].updated);
                    File.WriteAllText(Path.Combine(folder,IdentityName),Guid.NewGuid().ToString("N"));
                    File.WriteAllText(Path.Combine(folder,ImportedName),"legacy");
                }
                File.WriteAllText(Path.Combine(staging,"format"),"1");
                Directory.Move(staging,SlotsRoot);
                return true;
            }
            catch(Exception e) when(FileError(e)){
                if(Directory.Exists(SlotsRoot))return true;
                Debug.LogWarning("Sector 17 slot import: "+e.Message);return false;
            }
            finally{RemoveStage(staging,StorageRoot,stagingPrefix);}
        }

        static WorldSlotInfo ReadSlotFolder(int id)
        {
            var empty=new WorldSlotInfo(id,null,null,DateTime.MinValue,false,false);
            string path=SlotPath(id);
            if(!Directory.Exists(path))return File.Exists(path)?new WorldSlotInfo(id,null,null,DateTime.MinValue,true,false):empty;
            try {
                if(Reparse(path))return new WorldSlotInfo(id,null,null,DateTime.MinValue,true,false);
                string identity=Path.Combine(path,IdentityName);
                bool validId=File.Exists(identity) && !Reparse(identity);
                string key=validId?File.ReadAllText(identity).Trim():null;
                bool imported=File.Exists(Path.Combine(path,ImportedName));
                if(!Guid.TryParseExact(key,"N",out _))
                    return new WorldSlotInfo(id,"damaged:"+Directory.GetCreationTimeUtc(path).Ticks,null,DateTime.MinValue,true,imported);
                string named=Path.Combine(path,CheckpointName);
                if(File.Exists(named) && !Reparse(named)){
                    var state=TryRead(named,null);
                    if(state!=null)return new WorldSlotInfo(id,key,state,File.GetLastWriteTimeUtc(named),true,imported);
                }
                string back=named+".bak";
                if(File.Exists(back) && !Reparse(back)){
                    var state=TryRead(back,null);
                    if(state!=null)return new WorldSlotInfo(id,key,state,File.GetLastWriteTimeUtc(back),true,imported);
                }
                return new WorldSlotInfo(id,key,null,DateTime.MinValue,true,imported);
            }
            catch(Exception e) when(FileError(e)){
                Debug.LogWarning("Sector 17 slot read: "+e.Message);
                return new WorldSlotInfo(id,null,null,DateTime.MinValue,true,false);
            }
        }

        internal static WorldSlotInfo[] WorldSlots()
        {
            bool initialized=EnsureSlots();
            var result=new WorldSlotInfo[SlotCount];
            for(int i=0;i<result.Length;i++)result[i]=initialized?ReadSlotFolder(i+1):new WorldSlotInfo(i+1,null,null,DateTime.MinValue,true,false);
            return result;
        }

        internal static WorldSlotInfo ReadSlot(int id)=>ValidSlot(id) && EnsureSlots()?ReadSlotFolder(id):
            new WorldSlotInfo(id,null,null,DateTime.MinValue,true,false);

        internal static bool CreateSlot(int id,ExpeditionSave state)
        {
            if(!ValidSlot(id) || state==null || !EnsureSlots() || ReadSlotFolder(id).Occupied)return false;
            const string prefix=".slot-create-";
            string staging=Path.Combine(SlotsRoot,prefix+Guid.NewGuid().ToString("N"));
            try {
                if(Reparse(SlotsRoot))return false;
                Directory.CreateDirectory(staging);
                File.WriteAllText(Path.Combine(staging,CheckpointName),JsonUtility.ToJson(state,true));
                if(TryRead(Path.Combine(staging,CheckpointName),state.seed)==null)return false;
                File.WriteAllText(Path.Combine(staging,IdentityName),Guid.NewGuid().ToString("N"));
                Directory.Move(staging,SlotPath(id));
                return true;
            }
            catch(Exception e) when(FileError(e)){Debug.LogWarning("Sector 17 slot creation: "+e.Message);return false;}
            finally{RemoveStage(staging,SlotsRoot,prefix);}
        }

        // A slot's write authority is its canonical identity file, not repeated
        // deserialization of an unrelated megabyte-scale checkpoint.
        static bool SlotIdentityMatches(int id,string key)
        {
            string folder=SlotPath(id);
            if(!Directory.Exists(SlotsRoot)||Reparse(SlotsRoot)||!Directory.Exists(folder)||Reparse(folder))return false;
            string identity=Path.Combine(folder,IdentityName);
            return File.Exists(identity)&&!Reparse(identity)&&
                string.Equals(File.ReadAllText(identity).Trim(),key,StringComparison.Ordinal);
        }

        internal static bool WriteSlot(int id,string key,ExpeditionSave state)
        {
            if(!ValidSlot(id)||state==null||!Guid.TryParseExact(key,"N",out _)||!EnsureSlots())return false;
            string file=Path.Combine(SlotPath(id),CheckpointName);
            string staging=file+".tmp-"+Guid.NewGuid().ToString("N"),back=file+".bak";
            try {
                if(!SlotIdentityMatches(id,key)||
                    File.Exists(file)&&Reparse(file)||File.Exists(back)&&Reparse(back))return false;
                File.WriteAllText(staging,JsonUtility.ToJson(state,true));
                if(TryRead(staging,state.seed)==null||!SlotIdentityMatches(id,key))return false;

                // Validate the existing primary exactly once at the commit boundary.
                // A valid but differently-seeded primary is NOT a reason to use its
                // backup. If primary is damaged/missing, require a valid same-seed backup.
                bool primaryExists=File.Exists(file);
                if(primaryExists&&Reparse(file)||File.Exists(back)&&Reparse(back))return false;
                var primary=primaryExists?TryRead(file,null):null;
                if(primary!=null?primary.seed!=state.seed:TryRead(back,state.seed)==null)return false;

                if(!SlotIdentityMatches(id,key)||File.Exists(file)!=primaryExists||
                    primaryExists&&Reparse(file)||File.Exists(back)&&Reparse(back))return false;
                if(primaryExists){
                    // Never replace a last known good backup with a corrupt primary.
                    File.Replace(staging,file,primary!=null?back:null);
                }
                else File.Move(staging,file);
                return true;
            }
            catch(Exception e) when(FileError(e)){Debug.LogWarning("Sector 17 slot checkpoint: "+e.Message);return false;}
            finally{try{if(File.Exists(staging))File.Delete(staging);}catch(Exception e) when(FileError(e)){Debug.LogWarning(e.Message);}}
        }

        internal static bool ArchiveSlot(int id,string key)
        {
            if(!ValidSlot(id) || string.IsNullOrEmpty(key) || !EnsureSlots())return false;
            var slot=ReadSlotFolder(id);
            if(!slot.Occupied || slot.Key!=key)return false;
            string path=SlotPath(id), backupRoot=Path.Combine(SlotsRoot,"archive");
            try{
                if(Reparse(SlotsRoot) || !Directory.Exists(path) || Reparse(path))return false;
                Directory.CreateDirectory(backupRoot);
                if(Reparse(backupRoot))return false;
                string archive=Path.Combine(backupRoot,"slot-"+id.ToString("00")+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
                if(ReadSlotFolder(id).Key!=key)return false;
                Directory.Move(path,archive);
                return true;
            }
            catch(Exception e) when(FileError(e)){Debug.LogWarning("Sector 17 slot archive: "+e.Message);return false;}
        }
    }
}

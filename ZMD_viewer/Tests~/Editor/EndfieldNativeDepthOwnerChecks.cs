using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HoShader.ZMDURP.Universal;
using Newtonsoft.Json;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldNativeDepthOwnerChecks
    {
        public static void Run()
        {
            var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
            Need(viewer!=null,"Viewer missing.");int previous=viewer.selectedCharacter;
            EndfieldNativeRimDepth source=null;Transform subject=null;HoShader.ZMDURP.EndfieldPunctualPublisher publisher=null;
            Matrix4x4 map=default,publisherMap=default,floorMap=default;bool enabled=false;
            var rows=new List<object>();bool passed=false;string error=null;
            try
            {
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId=="chr_0025_ardelia");
                Need(index>=0&&viewer.SelectCharacter(index),"Ardelia missing.");source=viewer.Character.controls.previewCamera.GetComponent<EndfieldNativeRimDepth>();
                Need(source!=null&&source.stage.Length==2,"Saved source40-54 contract missing.");
                subject=source.subject;publisher=source.sourceFrame;map=source.sourceToWorld;publisherMap=publisher.sourceToWorld;
                floorMap=source.stage[1].sourceObjectToWorld;enabled=source.enabled;
                Type product=typeof(EndfieldNativeRimDepth).Assembly.GetType("HoShader.ZMDURP.Universal.EndfieldNativeRimDepthProduct");
                var completion=product.GetNestedType("Completion",BindingFlags.NonPublic);
                var match=product.GetMethod("MatchesOwner",BindingFlags.Static|BindingFlags.NonPublic);Need(match!=null,"Production owner check missing.");
                object snapshot=Activator.CreateInstance(completion,true);
                Set("sourceId",source.GetInstanceID());Set("sourceFrameId",publisher.GetInstanceID());Set("subjectId",subject.GetInstanceID());
                Set("sourceToWorld",map);Set("floorMesh",source.stage[1].mesh);Set("floorObjectToSource",floorMap);
                Check("exact source owner/frame/map/floor",true);
                Set("sourceId",0);Check("wrong producer identity",false);Set("sourceId",source.GetInstanceID());
                Set("sourceFrameId",0);Check("wrong source-frame identity",false);Set("sourceFrameId",publisher.GetInstanceID());
                Set("subjectId",0);Check("wrong actor identity",false);Set("subjectId",subject.GetInstanceID());
                source.enabled=false;Check("disabled installed producer",false);source.enabled=enabled;
                source.subject=null;Check("missing current subject",false);source.subject=subject;
                source.sourceFrame=null;Check("missing current source frame",false);source.sourceFrame=publisher;
                var shifted=map;shifted.m03+=.03125f;source.sourceToWorld=shifted;publisher.sourceToWorld=shifted;
                Check("both current maps changed together after recording",false);source.sourceToWorld=map;publisher.sourceToWorld=publisherMap;
                var shiftedFloor=floorMap;shiftedFloor.m23+=.015625f;source.stage[1].sourceObjectToWorld=shiftedFloor;
                Check("source floor binding changed after recording",false);source.stage[1].sourceObjectToWorld=floorMap;
                Set("floorMesh",null);Check("wrong recorded floor mesh",false);Set("floorMesh",source.stage[1].mesh);
                Check("restored exact source contract",true);passed=true;
                void Set(string name,object value)=>completion.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(snapshot,value);
                void Check(string name,bool expected)
                {
                    object[] args={snapshot,source,null};bool actual=(bool)match.Invoke(null,args);
                    rows.Add(new{name,expected,actual,reason=(string)args[2]});Need(actual==expected,"Owner check mismatch: "+name);
                }
            }
            catch(Exception failure){error=failure.ToString();throw;}
            finally
            {
                if(source!=null){source.subject=subject;source.sourceFrame=publisher;source.sourceToWorld=map;source.enabled=enabled;source.stage[1].sourceObjectToWorld=floorMap;}
                if(publisher!=null)publisher.sourceToWorld=publisherMap;
                if(previous>=0&&viewer.selectedCharacter!=previous)viewer.SelectCharacter(previous);
                Directory.CreateDirectory("TestResults/ArdeliaFurSource/OutlineEntry");
                File.WriteAllText("TestResults/ArdeliaFurSource/OutlineEntry/owner-snapshot-checks.json",JsonConvert.SerializeObject(new{schema="endfield-source-depth-owner-snapshot-v1",passed,error,scope="Actual production MatchesOwner predicate with loaded engine identities and exact frozen map/floor fields. No render, GPU context/resource, assets or scene saves; separate scene checks cover physical DSV pairs.",rows},Formatting.Indented));
            }
        }
        static void Need(bool value,string text){if(!value)throw new InvalidOperationException(text);}
    }
}

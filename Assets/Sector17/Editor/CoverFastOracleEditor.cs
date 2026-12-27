using System;
using System.Reflection;
using UnityEngine;
// CPU-only Unity Editor entry point. Invoke with -batchmode -nographics -executeMethod CoverFastOracleEditor.Run.
public static class CoverFastOracleEditor
{
    public static void Run()
    {
        var t=Type.GetType("Sector17.CoverPlanningOracle, Assembly-CSharp",true);
        try{t.GetMethod("Run",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);}
        catch(TargetInvocationException ex){throw ex.InnerException??ex;}
    }
}

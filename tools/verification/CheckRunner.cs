using System;
using System.Reflection;
using NUnit.Framework;
public static class CheckRunner {
 public static int Main(){int pass=0,fail=0;foreach(var type in Assembly.GetExecutingAssembly().GetTypes())foreach(var m in type.GetMethods())if(m.GetCustomAttributes(typeof(TestAttribute),true).Length>0){try{m.Invoke(Activator.CreateInstance(type),null);Console.WriteLine("PASS "+m.Name);pass++;}catch(Exception ex){Console.WriteLine("FAIL "+m.Name+": "+(ex.InnerException??ex).Message);fail++;}}Console.WriteLine("RESULT "+pass+" passed; "+fail+" failed");return fail==0?0:1;}
}

from __future__ import print_function
import System,Rhino,os,traceback
folder=os.path.dirname(os.path.abspath(__file__))
log=os.path.join(folder,"WindowsGH2.log")
try:
    System.IO.File.WriteAllText(log,str(Rhino.RhinoApp.Version)+"\n")
    lib=System.Reflection.Assembly.LoadFrom(os.path.join(folder,"WindowsGH2.dll"))
    lib.GetType("WindowsGH2").GetMethod("Run").Invoke(None,System.Array[System.Object]([os.path.join(folder,"WireSensei-GH2.rhp"),log]))
except:
    System.IO.File.AppendAllText(log,traceback.format_exc())

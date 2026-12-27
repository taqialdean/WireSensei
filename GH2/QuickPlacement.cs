// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Grasshopper2.Components;
using Grasshopper2.Doc;
using Grasshopper2.Framework;
using Grasshopper2.Parameters;
using Grasshopper2.Parameters.Special;
using Grasshopper2.UI;
using Grasshopper2.UI.Canvas;
using Grasshopper2.Undo;
using Grasshopper2.Undo.Actions;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Creates GH2-native quick-creation objects (Number Slider, Text Input /
    /// Value components and Expression) from the shared <see cref="QuickCreate"/> grammar. Objects
    /// are configured with GH2's own parameter types/values so settings survive
    /// saving, and optional wiring reuses the same compatibility policy and
    /// one-step undo pattern as ordinary placements.
    /// </summary>
    internal static class QuickPlacement
    {
        /// <summary>Native variable symbol order accepted by GH2's Expression component.</summary>
        const string VariableSymbols="xyzuvwabcdefghijklmnopqrst";

        /// <summary>
        /// Adds one quick-created object for a wire drag or shortcut search.
        /// Reverse drags from a free numeric input connect a slider/numeric panel/
        /// expression output; forward drags can feed an expression input or a
        /// Panel used for inspection. Existing incoming wires are preserved.
        /// </summary>
        internal static void Add(Canvas canvas,IParameter origin,bool reverse,PointF at,Entry entry)
        {
            var recipe=entry?.Recipe;
            if(recipe==null)throw new ArgumentNullException(nameof(entry));
            var doc=canvas?.Document;
            if(doc==null)throw new InvalidOperationException("No active GH2 document.");
            bool reverseConnect=reverse && origin!=null && origin.Inputs.Count==0;
            bool integerInput=reverseConnect && IsInteger(origin);
            var item=Create(recipe,integerInput);
            if(item==null)throw new InvalidOperationException("Could not create "+entry.Name+".");
            IParameter source=null,target=null;
            string reason=null;
            if(origin!=null){
                if(reverse){
                    if(origin.Inputs.Count!=0){
                        reason="existing source preserved";
                    }else if(IsPanel(recipe)){
                        // Value recipes with numeric text may feed numeric inputs
                        // (or generic wildcard arithmetic inputs); text recipes
                        // (Text Input or Value string) may feed text inputs.
                        bool textRecipe=recipe.PanelStyle=="Text";
                        if(recipe.PanelStyle!="Text" && recipe.CanSupplyNumber(integerInput) && AcceptsNumber(origin)){
                            source=item as IParameter;
                            target=origin;
                        }else if(AcceptsText(origin) || (textRecipe && SocketContract.From(origin).IsWildcard)){
                            // A quote-prefixed Text Input is plain text, so it may
                            // also feed an untyped/generic socket (matching GH1).
                            source=item as IParameter;
                            target=origin;
                        }else reason="panel value does not fit this input";
                    }else{
                        var decision=ConnectionPolicy.Choose(item,origin,true);
                        if(decision.Chosen!=null){source=decision.Chosen;target=origin;}
                        else reason=decision.Summary;
                    }
                }else{
                    if(IsExpression(recipe)){
                        if(!Gh2Preferences.Current.SmartConnections)reason="smart connections are off";
                        else if(!ConnectionPolicy.CanFeedExpression(origin))reason="source cannot supply a numeric value";
                        else{
                            var decision=ConnectionPolicy.Choose(item,origin,false);
                            if(decision.Chosen!=null){source=origin;target=decision.Chosen;}
                            else reason=decision.Summary;
                        }
                    }else reason="this quick object has no input socket";
                }
            }
            var actions=new ActionList();
            if(!doc.Objects.Add(item,at))throw new InvalidOperationException("GH2 declined quick placement.");
            bool linked=false;
            try{
                actions.Add(new CreateObjectAction(item));
                if(source!=null && target!=null &&
                   (canvas.AllowedActions.MakeWireFilter?.Invoke((source,target))??true))
                    linked=Connections.Connect(source,target,actions);
                doc.Undo.Do(new VerbNoun("Create",entry.Name),actions);
                if(linked)Gh2Learning.Watch(doc,source,target);
            }catch{
                if(linked)Connections.Disconnect(source,target,new ActionList());
                doc.Objects.Remove(item);
                throw;
            }
            item.Expire();
            if(target!=null)target.Expire();
            canvas.Invalidate();
            WirePlugin.LastTiming+="\nQuick "+entry.Name+(linked?" connected to "+target.Nomen.Name:" placed without a wire"+
                (string.IsNullOrEmpty(reason)?"":" ("+reason+")"));
        }

        /// <summary>True for the quick-created panel recipe.</summary>
        static bool IsPanel(QuickCreate recipe)=>recipe!=null && recipe.Kind=="Panel";
        /// <summary>True for the quick-created expression recipe.</summary>
        static bool IsExpression(QuickCreate recipe)=>recipe!=null && recipe.Kind=="Expression";

        /// <summary>Creates and configures one quick object without adding it to a document.</summary>
        static IDocumentObject Create(QuickCreate recipe,bool integerInput)
        {
            if(recipe.Kind=="Number Slider")return CreateSlider(recipe,integerInput);
            if(recipe.Kind=="Panel"){
                // GH2 has no editable GH1-style text Panel input. Quote
                // recipes use GH2's native Text Input component; double-slash
                // recipes use GH2's Value component, which parses text into
                // native numbers/text ("//99" -> int, "//-0.25" -> double).
                if(recipe.PanelStyle=="Text"){
                    var text=new TextInputObject("Text Input",recipe.Code??"");
                    return text;
                }
                var value=new ValueObject();
                value.AssignTextAndValue(recipe.Code??"");
                // Bare // (empty text) must still be a usable Value component;
                // AssignTextAndValue("") leaves Value null, so use the
                // non-public setter via reflection to store explicit empty text.
                if(value.Value==null){
                    var setter=typeof(ValueObject).GetProperty("Value",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                    if(setter!=null && setter.CanWrite)setter.SetValue(value,"",null);
                }
                return value;
            }
            if(recipe.Kind=="Expression")return CreateExpression(recipe);
            return null;
        }

        /// <summary>
        /// Builds a native GH2 NumberSliderObject with the parsed range,
        /// precision and current value. Integer destinations force zero
        /// decimals so the slider steps in whole numbers.
        /// </summary>
        static NumberSliderObject CreateSlider(QuickCreate recipe,bool integerInput)
        {
            var number=CreateNumber(recipe,integerInput);
            if(number==null)return null;
            var slider=new NumberSliderObject("Slider",number);
            // Apply the limits explicitly after construction so both the
            // current value and the domain come from our parsed UiNumber.
            slider.InternalSlider.SetLimits(number);
            return slider;
        }

        /// <summary>
        /// Converts one parsed numeric recipe into a GH2 UiNumber. Single
        /// numbers use GH2's native TryParse (preserving typed decimals and
        /// choosing sensible limits); two/three-field ranges use the explicit
        /// minimum, current value, maximum and precision.
        /// </summary>
        static UiNumber CreateNumber(QuickCreate recipe,bool integerInput)
        {
            var n=recipe.Numbers??new decimal[0];
            if(n.Length<=1 && UiNumber.TryParse(recipe.Code??"",out var parsed)){
                if(!integerInput)return parsed;
                decimal value=Math.Round(parsed.Value);
                decimal lower=parsed.HasLowerLimit?Math.Ceiling(parsed.Lower):value-10;
                decimal upper=parsed.HasUpperLimit?Math.Floor(parsed.Upper):value+10;
                if(upper<=lower)upper=lower+1;
                if(value<lower)value=lower;
                if(value>upper)value=upper;
                return new UiNumber(0,value,lower,upper);
            }
            if(n.Length==0)return null;
            int precision=integerInput?0:recipe.Precision;
            decimal lo=n[0],current=n.Length==3?n[1]:n[0],hi=n[n.Length-1];
            if(integerInput){
                lo=Math.Round(lo);current=Math.Round(current);hi=Math.Round(hi);
                if(hi<=lo)hi=lo+1;
                if(current<lo)current=lo;
                if(current>hi)current=hi;
            }
            return new UiNumber(precision,current,lo,hi);
        }

        /// <summary>
        /// Emits GH2's own Expression component, trims its variable inputs to
        /// the formula's variables, maps the declared f(variable) name to the
        /// primary native variable x and writes the validated formula into the
        /// native Code property. Invalid expressions leave CompileMessage set
        /// by GH2 instead of crashing placement.
        /// </summary>
        static Component CreateExpression(QuickCreate recipe)
        {
            var proxy=ObjectProxies.Proxies.FirstOrDefault(p=>p!=null && !p.Obsolete && p.Type!=null &&
                string.Equals(p.Type.FullName,"MathsComponents.Scripting.ExpressionComponent",StringComparison.Ordinal));
            var expr=proxy?.Emit(null) as Component;
            if(expr==null)return null;
            string code=NormalizeExpressionFormula(recipe.Variable,recipe.Code,out int inputs,out string[] names);
            // ExpressionComponent starts with two placeholder inputs; remove
            // extras from the end so f(x)=... has one input and f(x)=...y two.
            var undoList=new Grasshopper2.Undo.ActionList();
            while(expr.Parameters.InputCount>inputs&&expr.Parameters.InputCount>0)
                expr.Parameters.RemoveInput(expr.Parameters.InputCount-1,undoList);
            var property=expr.GetType().GetProperty("Code",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            if(property==null || !property.CanWrite || property.PropertyType!=typeof(string))return null;
            property.SetValue(expr,code,null);
            var actualInputs=expr.Parameters.Inputs.ToList();
            for(int i=0;i<names.Length&&i<actualInputs.Count;i++){
                try{actualInputs[i].UserName=names[i];}catch(Exception){/* display names are cosmetic */}
            }
            return expr;
        }

        /// <summary>
        /// Normalises a parsed quick-create expression for GH2's native
        /// Expression component. The declared variable becomes x (primary
        /// input); other native x/y/z... symbols in the formula increase the
        /// input count. Returns the code, count and preferred input names.
        /// </summary>
        internal static string NormalizeExpressionFormula(string variable,string formula,out int inputs,out string[] names)
        {
            formula=formula??"";
            variable=string.IsNullOrWhiteSpace(variable)?"x":variable.Trim();
            string code=Regex.Replace(formula,@"(?<![A-Za-z0-9_])"+Regex.Escape(variable)+@"(?![A-Za-z0-9_])","x",RegexOptions.IgnoreCase);
            int highest=0;
            foreach(Match match in Regex.Matches(code,@"(?<![A-Za-z0-9_])[A-Za-z](?![A-Za-z0-9_])")){
                int index=VariableSymbols.IndexOf(char.ToLowerInvariant(match.Value[0]));
                if(index>highest)highest=index;
            }
            inputs=highest+1;
            names=new string[inputs];
            for(int i=0;i<inputs;i++)names[i]=VariableSymbols[i].ToString();
            return code;
        }

        /// <summary>True when a port's declared type accepts an integer value.</summary>
        static bool IsInteger(IParameter port)
        {
            var declared=SocketContract.From(port).DeclaredType;
            return declared==typeof(int)||declared==typeof(long)||declared==typeof(short)||
                declared==typeof(byte)||declared==typeof(uint)||declared==typeof(ulong)||
                declared==typeof(ushort)||declared==typeof(sbyte);
        }

        /// <summary>True when a port's declared type is a number (integer or floating).</summary>
        static bool IsNumeric(IParameter port)
        {
            var declared=SocketContract.From(port).DeclaredType;
            return IsInteger(port)||declared==typeof(double)||declared==typeof(float)||declared==typeof(decimal);
        }

        /// <summary>
        /// True when a numeric quick value can be offered to this input: a
        /// concrete numeric socket, or a generic wildcard parameter such as
        /// GH2's arithmetic Value inputs whose type is decided at solve time.
        /// </summary>
        static bool AcceptsNumber(IParameter port)
        {
            var contract=SocketContract.From(port);
            return IsNumeric(port)||contract.IsWildcard;
        }

        /// <summary>True when an input port's declared type is text.</summary>
        static bool AcceptsText(IParameter port)
        {
            var contract=SocketContract.From(port);
            return contract.DeclaredType==typeof(string) ||
                (contract.ParameterClass??"").IndexOf("Text",StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
}

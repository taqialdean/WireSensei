// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using Grasshopper2.Parameters;
using Grasshopper2.Parameters.Standard;
using Grasshopper2.Types;
using Grasshopper2.Types.Fields;
using Rhino.Geometry;

namespace WireSensei.GH2
{
    /// <summary>
    /// Broad kind of data contract a GH2 parameter exposes. This is host data
    /// shape only; scoring policy lives in ConnectionPolicy.
    /// </summary>
    internal enum SocketFamily
    {
        /// <summary>Untyped data socket that accepts or produces anything.</summary>
        Wildcard,
        /// <summary>Broad curve parameter interpreted through CurveBroker.</summary>
        CurveBroker,
        /// <summary>Broad surface parameter interpreted through SurfaceBroker.</summary>
        SurfaceBroker,
        /// <summary>Broad number-like parameter.</summary>
        Numeric,
        /// <summary>Scalar or vector Field parameter.</summary>
        Field,
        /// <summary>Concrete parameter type, including ordinary geometry and value parameters.</summary>
        Concrete
    }

    /// <summary>
    /// Snapshot of the live GH2 contract carried by one <see cref="IParameter"/>.
    /// It records the concrete assistant type, fallback generic argument, broad
    /// parameter family, type flavour, access, requirement and family-specific
    /// flags. It never replaces the live parameter and is rebuilt on each
    /// decision so configurable component sockets cannot become stale.
    /// </summary>
    internal sealed class SocketContract
    {
        /// <summary>The live parameter this snapshot describes.</summary>
        internal IParameter Parameter;
        /// <summary>Short CLR class name of the parameter implementation.</summary>
        internal string ParameterClass;
        /// <summary>Effective declared data type, or null for wildcard sockets.</summary>
        internal Type DeclaredType;
        /// <summary>Broad family used by ConnectionPolicy for type-family rules.</summary>
        internal SocketFamily Family;
        /// <summary>GH2 type flavour (Struct, Class, Abstract, Unset, ...).</summary>
        internal TypeFlavour Flavour;
        /// <summary>How GH2 gathers data from this socket.</summary>
        internal Access Access;
        /// <summary>Runtime access variability of the socket.</summary>
        internal AccessVariability Variability;
        /// <summary>Whether the socket must exist or may be missing/null.</summary>
        internal Requirement Requirement;
        /// <summary>True when a FieldParameter carries a scalar magnitude hint.</summary>
        internal bool HasScalarFieldHint;
        /// <summary>True when SurfaceParameter accepts Mesh values.</summary>
        internal bool SurfaceAcceptsMeshes;
        /// <summary>NumericParameter exotic filter text, kept only for traces.</summary>
        internal string ExoticFilter;

        /// <summary>True when this socket has no declared type and accepts any data.</summary>
        internal bool IsWildcard=>DeclaredType==null || Family==SocketFamily.Wildcard;

        /// <summary>
        /// Human-readable type label used by the palette scope line. Concrete
        /// types use their short type name; untyped parameters fall back to a
        /// cleaned class name as in the 0.2.7 palette.
        /// </summary>
        internal string DisplayName
        {
            get
            {
                if(DeclaredType!=null)return DeclaredType.Name;
                var name=(ParameterClass??"").Replace("Parameter","");
                if(string.IsNullOrEmpty(name))return "Data";
                return name=="Numeric"?"Number":name;
            }
        }

        /// <summary>
        /// Reads a live GH2 parameter into a contract snapshot. Order matters:
        /// an explicit type assistant wins, then a generic Parameter&lt;T&gt;
        /// argument, then GH2's broad parameter classes. This covers both the
        /// typed parameters and the broker/field classes that return no
        /// concrete type from TypeAssistantWeak.
        /// </summary>
        internal static SocketContract From(IParameter port)
        {
            if(port==null)throw new ArgumentNullException(nameof(port));
            var contract=new SocketContract
            {
                Parameter=port,
                ParameterClass=port.GetType().Name,
                Flavour=port.TypeFlavour,
                Access=port.Access,
                Variability=port.AccessVariability,
                Requirement=port.Requirement
            };

            // Step 1: use the type assistant when it exposes a concrete type.
            // Some parameters expose System.Object, which is a wildcard.
            var assistant=port.TypeAssistantWeak;
            Type declared=assistant==null?null:assistant.Type;
            if(declared==typeof(object))declared=null;

            // Step 2: generic parameters such as FieldParameter carry their
            // declared type only on Parameter<T>/IParameter<T>.
            if(declared==null)declared=GenericArgument(port);

            // Step 3: classify broad parameter classes before falling back to
            // a concrete type. Curve/Surface/Numeric are broker families in GH2,
            // while GenericParameter deliberately accepts any data.
            var generic=port as GenericParameter;
            var curve=port as CurveParameter;
            var surface=port as SurfaceParameter;
            var numeric=port as NumericParameter;
            var field=port as FieldParameter;
            if(generic!=null)
            {
                contract.Family=SocketFamily.Wildcard;
                declared=null;
            }
            else if(curve!=null)
            {
                contract.Family=SocketFamily.CurveBroker;
                if(declared==null)declared=typeof(Curve);
            }
            else if(surface!=null)
            {
                contract.Family=SocketFamily.SurfaceBroker;
                if(declared==null)declared=typeof(Surface);
                contract.SurfaceAcceptsMeshes=surface.AcceptMeshes;
            }
            else if(numeric!=null)
            {
                contract.Family=SocketFamily.Numeric;
                if(declared==null)declared=typeof(double);
                contract.ExoticFilter=numeric.ExoticFilter.ToString();
            }
            else if(field!=null)
            {
                contract.Family=SocketFamily.Field;
                if(declared==null)declared=typeof(Field);
                contract.HasScalarFieldHint=field.Hint!=null;
            }
            else if(declared==null)
            {
                // ScriptVariableParameter, SiteParameter, EntwineInput and any
                // future untyped parameter keep the old wildcard behaviour.
                contract.Family=SocketFamily.Wildcard;
            }
            else if(declared==typeof(Field) || typeof(Field).IsAssignableFrom(declared))
            {
                contract.Family=SocketFamily.Field;
            }
            else
            {
                contract.Family=SocketFamily.Concrete;
            }

            contract.DeclaredType=declared==typeof(object)?null:declared;
            // GH2 Value / Text Input quick objects are parameter objects whose
            // runtime value decides what they can feed (//ge is text, //99 is a
            // number). Reflect that value type into the contract so a text
            // Value cannot enter a numeric Expression socket while numeric
            // Values still match at the numeric tier.
            if(TryValueObjectContract(port,out var valueType))
            {
                contract.DeclaredType=valueType;
                contract.Family=valueType==null?SocketFamily.Wildcard:SocketFamily.Concrete;
                return contract;
            }
            // GH2 Expression components expose loosely typed variant inputs and
            // results. For wiring they behave as numeric values: treating them
            // as Number keeps numeric connections (slider/panel/Expression)
            // while preventing an untyped result from falling into the generic
            // wildcard path and wiring into a Curve or other non-numeric socket.
            if(IsExpressionParameter(port))
            {
                contract.DeclaredType=typeof(double);
                contract.Family=SocketFamily.Concrete;
            }
            return contract;
        }

        /// <summary>
        /// Reads the runtime value type of GH2's ValueObject / TextInputObject
        /// parameter objects. Numeric values map to double, text/toggle/null
        /// map to its own type (empty or unknown stays string/wildcard) so text
        /// Values never pass as numeric sources.
        /// </summary>
        static bool TryValueObjectContract(IParameter port,out Type declared)
        {
            declared=null;
            if(port==null)return false;
            string name=port.GetType().Name;
            if(name=="TextInputObject"){declared=typeof(string);return true;}
            if(name!="ValueObject")return false;
            object value=null;
            try{
                var property=port.GetType().GetProperty("Value",System.Reflection.BindingFlags.Instance|
                    System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
                value=property?.GetValue(port,null);
            }catch{value=null;}
            if(value==null){declared=typeof(string);return true;}
            if(value is string){declared=typeof(string);return true;}
            if(value is bool){declared=typeof(bool);return true;}
            var type=value.GetType();
            if(type==typeof(byte)||type==typeof(sbyte)||type==typeof(short)||type==typeof(ushort)||
               type==typeof(int)||type==typeof(uint)||type==typeof(long)||type==typeof(ulong)||
               type==typeof(float)||type==typeof(double)||type==typeof(decimal))
            {
                declared=typeof(double);
                return true;
            }
            declared=type;
            return true;
        }

        /// <summary>True when a live parameter belongs to GH2's native Expression component.</summary>
        static bool IsExpressionParameter(IParameter port)
        {
            try
            {
                var owner=port?.ParentObject;
                return owner!=null && string.Equals(owner.GetType().FullName,"MathsComponents.Scripting.ExpressionComponent",StringComparison.Ordinal);
            }
            catch{return false;}
        }

        /// <summary>
        /// Finds the T argument on the first Parameter&lt;T&gt; or IParameter&lt;T&gt;
        /// base type. Returns null for non-generic parameters.
        /// </summary>
        static Type GenericArgument(IParameter port)
        {
            for(var type=port.GetType();type!=null;type=type.BaseType)
            {
                if(type.IsGenericType && (type.GetGenericTypeDefinition()==typeof(Parameter<>) ||
                                          type.GetGenericTypeDefinition()==typeof(IParameter<>)))
                {
                    var argument=type.GetGenericArguments()[0];
                    return argument==typeof(object)?null:argument;
                }
            }
            return null;
        }

        /// <summary>
        /// Compact one-line contract description for decision traces and test
        /// assertions. Keeps the host-specific facts visible at the point where
        /// a connection decision is made.
        /// </summary>
        internal string Describe()
        {
            var text=ParameterClass+" | type="+(DeclaredType==null?"wildcard":DeclaredType.Name)+
                " | family="+Family+" | flavour="+Flavour+" | access="+Access+
                " | requirement="+Requirement+" | variability="+Variability;
            if(Family==SocketFamily.Field)text+=" | fieldHint="+(HasScalarFieldHint?"scalar":"none");
            if(Family==SocketFamily.SurfaceBroker)text+=" | acceptMeshes="+SurfaceAcceptsMeshes;
            return text;
        }
    }
}

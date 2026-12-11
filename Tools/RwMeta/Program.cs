using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

class Provider : ISignatureTypeProvider<string, object?>
{
    public string GetArrayType(string e, ArrayShape s) => e + "[]";
    public string GetByReferenceType(string e) => "ref " + e;
    public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
    public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
    public string GetGenericMethodParameter(object? c, int i) => "!!" + i;
    public string GetGenericTypeParameter(object? c, int i) => "!" + i;
    public string GetModifiedType(string m, string u, bool r) => u;
    public string GetPinnedType(string e) => e;
    public string GetPointerType(string e) => e + "*";
    public string GetPrimitiveType(PrimitiveTypeCode t) => t.ToString();
    public string GetSZArrayType(string e) => e + "[]";
    public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) { var td = r.GetTypeDefinition(h); return Full(r.GetString(td.Namespace), r.GetString(td.Name)); }
    public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k) { var tr = r.GetTypeReference(h); return Full(r.GetString(tr.Namespace), r.GetString(tr.Name)); }
    public string GetTypeFromSpecification(MetadataReader r, object? c, TypeSpecificationHandle h, byte k) => "spec";
    static string Full(string ns, string n) => string.IsNullOrEmpty(ns) ? n : ns + "." + n;
}

class Program
{
    static void Main(string[] args)
    {
        using var fs = File.OpenRead(args[0]);
        using var pe = new PEReader(fs);
        var r = pe.GetMetadataReader();
        var p = new Provider();
        foreach (var th in r.TypeDefinitions)
        {
            var td = r.GetTypeDefinition(th);
            if (r.GetString(td.Name) != "TileFinder") continue;
            foreach (var mh in td.GetMethods())
            {
                var m = r.GetMethodDefinition(mh);
                var name = r.GetString(m.Name);
                if (name != "RandomSettlementTileFor") continue;
                var sig = m.DecodeSignature(p, null);
                var names = m.GetParameters().Select(ph => r.GetString(r.GetParameter(ph).Name)).ToArray();
                Console.WriteLine(name + "(" + string.Join(", ", sig.ParameterTypes.Select((t, i) => t + " " + (i < names.Length ? names[i] : "?"))) + ") -> " + sig.ReturnType);
            }
        }
    }
}

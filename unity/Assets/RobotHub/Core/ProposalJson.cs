using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RobotHub
{
    // Deliberately restricted JSON grammar: objects, strings and int32 only.
    // Other valid JSON types have no meaning in the current proposal schema and are rejected.
    public static class ProposalJson
    {
        public static bool TryParse(string json, out Dictionary<string,object> proposal)
        {
            proposal=null;
            if(json==null || json.Length>4096) return false;
            try
            {
                var parser=new Parser(json); var value=parser.Object(0); parser.Space();
                if(!parser.End) return false;
                proposal=value; return true;
            }
            catch(FormatException) { return false; }
        }
        sealed class Parser
        {
            readonly string text; int index;
            public Parser(string text) { this.text=text; }
            public bool End => index==text.Length;
            char Peek => End ? '\0' : text[index];
            public void Space() { while(!End && (Peek==' ' || Peek=='\t' || Peek=='\r' || Peek=='\n')) index++; }
            void Take(char c) { Space(); if(Peek!=c) throw new FormatException(); index++; }
            public Dictionary<string,object> Object(int depth)
            {
                if(depth>1) throw new FormatException();
                Take('{'); var result=new Dictionary<string,object>(StringComparer.Ordinal); Space();
                if(Peek=='}') { index++; return result; }
                while(true)
                {
                    Space(); string key=String(); Take(':'); Space();
                    if(result.Count>=16 || result.ContainsKey(key)) throw new FormatException();
                    object value;
                    if(Peek=='{') value=Object(depth+1);
                    else if(Peek=='"') value=String();
                    else value=Integer();
                    result.Add(key,value); Space();
                    if(Peek=='}') { index++; return result; }
                    Take(',');
                }
            }
            int Integer()
            {
                int start=index;
                if(Peek=='-') index++;
                if(Peek<'0' || Peek>'9') throw new FormatException();
                if(Peek=='0') index++;
                else while(Peek>='0' && Peek<='9') index++;
                if(!int.TryParse(text.Substring(start,index-start),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int value)) throw new FormatException();
                return value;
            }
            string String()
            {
                Take('"'); var result=new StringBuilder();
                while(!End)
                {
                    char c=text[index++];
                    if(c=='"')
                    {
                        string value=result.ToString();
                        for(int i=0;i<value.Length;i++)
                            if(char.IsSurrogate(value[i]))
                            {
                                if(!char.IsHighSurrogate(value[i]) || i+1>=value.Length || !char.IsLowSurrogate(value[++i])) throw new FormatException();
                            }
                        return value;
                    }
                    if(c<32) throw new FormatException();
                    if(c=='\\')
                    {
                        if(End) throw new FormatException();
                        c=text[index++];
                        switch(c)
                        {
                            case '"': case '\\': case '/': break;
                            case 'b': c='\b'; break; case 'f': c='\f'; break;
                            case 'n': c='\n'; break; case 'r': c='\r'; break; case 't': c='\t'; break;
                            case 'u':
                                if(index+4>text.Length || !ushort.TryParse(text.Substring(index,4),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out var code)) throw new FormatException();
                                index+=4; c=(char)code; break;
                            default: throw new FormatException();
                        }
                    }
                    result.Append(c);
                    if(result.Length>512) throw new FormatException();
                }
                throw new FormatException();
            }
        }
    }
}

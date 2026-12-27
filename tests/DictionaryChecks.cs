using System;
class DictionaryChecks {
    static int Main(){
        if(WordLookup.Term(":dictate")!=null || WordLookup.Term(":DICT   vivid")!="vivid" ||
           WordLookup.Term(":dict")!="" || WordLookup.Term(":g vivid")!=null)return 1;
        var result=WordLookup.Parse(@"[{""word"":""test"",""phonetics"":[{}, {""text"":""/test/""}],""meanings"":[{""partOfSpeech"":""noun"",""definitions"":[{""definition"":""a trial"",""example"":""A short test.""},{}]},{""partOfSpeech"":""verb"",""definitions"":[{""definition"":""to assess""}]}]}]");
        if(result.Count!=2 || result[0].IPA!="/test/" || result[1].Speech!="verb" ||
           result[0].definition!="a trial" || result[0].example!="A short test." || WordLookup.Parse("[]").Count!=0)return 2;
        Console.WriteLine("Dictionary checks passed.");
        return 0;
    }
}

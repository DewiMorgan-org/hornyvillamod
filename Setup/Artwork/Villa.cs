internal sealed partial class IconArt
{
    const string Night = "122239";

    [System.STAThread]
    static void Main(string[] args) => Write(args[0], icon => icon.Villa());

    void Villa()
    {
        string top = "098E92";
        string baseColor = "0E4D62";
        Box(11,11,227,227,54,Night);
        Box(19,19,211,211,47,top,baseColor);
        Dot(166,85,small ? 38 : 41,small ? 38 : 41,"FFCE66");
        if (!small)
        {
            Star(132, 44, 12, "FFF4CB");
            Star(204, 46, 7, "FFF4CB");
            Path("M21,181 Q74,153 147,172 V211 H65 Q26,211 21,181Z",baseColor);
        }
        // Villa and shaded arch
        Path("M52,124 L114,74 L187,123 V201 H52Z","FFFDEB","FFE2A9");
        Path("M52,133 L114,81 L186,129 V146 L114,103 L52,151Z","F2AB73");
        Path("M27,123 L106,56 Q114,50 122,56 L199,119 L190,138 L114,81 L39,143Z",Night);
        Path("M34,124 L109,62 Q114,58 119,62 L196,124 L188,132 L114,75 L40,134Z","FF9268","FB635C");
        Path("M83,200 V160 A31,31 0 0 1 145,160 L145,200Z",baseColor,Night);
        if (!small)
        {
            Dot(114,112,9,9,baseColor);
            Path("M90,199 V161 A24,24 0 0 1 114,137 Q97,149 97,161 V199Z",top);
            Box(41,194,122,10,4,"FFDEAD");
        }
        // Installation badge
        Dot(191,191,63,63,Night);
        Dot(191,191,54,54,"84F0CD");
        Path("M180,153 H202 V189 H222 L191,223 L160,189 H180Z",Night);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static PixelFx.Px;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    /// <summary>The numeric core against values recorded from the JS core (Tests/Fixtures/core.json).</summary>
    public class CoreMathTests
    {
        /// <summary>Math.acos / Math.asin as Node 24 (V8, fdlibm) gives them: x, acos(x), asin(x) as bit patterns. The first
        /// 20 are inputs where the C library (Math.Acos / Math.Asin) differs in the last bit.</summary>
        private static readonly (ulong x, ulong acos, ulong asin)[] ACOS =
        {
                (0xBFEFF9997F7FF333UL, 0x4008D1050829BE66UL, 0xBFF8800EBC0F4FB5UL),
                (0xBFED5954BBFAB2AAUL, 0x4005DA79C3269508UL, 0xBFF292F83208FCF9UL),
                (0xBFEB1F7BAF763EF7UL, 0x4004A867E00AAD48UL, 0xBFF02ED46BD12D76UL),
                (0xBFE95C6390F2B8C7UL, 0x4003E2CB66D5478EUL, 0xBFED4736F2CCC40AUL),
                (0xBFE717BE60EE2F7DUL, 0x4003040C74A76A68UL, 0xBFE9CC3B2A154F71UL),
                (0xBFE4A38B90694717UL, 0x40022C971187FEB0UL, 0xBFE66E659D97A092UL),
                (0xBFE2C7042DE58E08UL, 0x400195476B6C8644UL, 0xBFE411270529BEE2UL),
                (0xBFE138C8B6627192UL, 0x40011CD317DADC8EUL, 0xBFE22F55B6E31805UL),
                (0xBFE0117EF76022FEUL, 0x4000C6601BD73758UL, 0xBFE0D589C6D48332UL),
                (0xBFD93DEB9DB27BD8UL, 0x3FFF9E9485907AD0UL, 0xBFD9F264C53136E1UL),
                (0xBFD30D3BD3A61A78UL, 0x3FFDF80E890BF956UL, 0xBFD3584CD31F30F9UL),
                (0xBFC3A8ED992751DCUL, 0x3FFB99991395726EUL, 0xBFC3BCEDFA8A2AB2UL),
                (0x3FCA070DB3340E18UL, 0x3FF5DB4041EF14A0UL, 0x3FCA35D892A8C3BEUL),
                (0x3FD48BF8A9A917F0UL, 0x3FF3E7486FAF6214UL, 0x3FD4EACB92532C13UL),
                (0x3FDA3F6E84B47EDCUL, 0x3FF25F1060C9D1D4UL, 0x3FDB0BABCDE96D13UL),
                (0x3FDF16E0FABE2DC0UL, 0x3FF1044DE2642A6AUL, 0x3FE03B5AE3C0055EUL),
                (0x3FE1A2203EE34440UL, 0x3FEF9705D39FEB9DUL, 0x3FE2ACF0D4E86E94UL),
                (0x3FE3DFF132E7BFE2UL, 0x3FECD2455CEEA392UL, 0x3FE571B14B99B69EUL),
                (0x3FE96587F572CB10UL, 0x3FE4EDBD63D28D73UL, 0x3FED563944B5CCBEUL),
                (0x3FECB1E33FF963C6UL, 0x3FDD58291197F5B3UL, 0x3FF1CBF10FDE2FACUL),
                (0x3FF0000000000000UL, 0x0000000000000000UL, 0x3FF921FB54442D18UL),
                (0xBFF0000000000000UL, 0x400921FB54442D18UL, 0xBFF921FB54442D18UL),
                (0x3FE0000000000000UL, 0x3FF0C152382D7366UL, 0x3FE0C152382D7366UL),
                (0xBFE0000000000000UL, 0x4000C152382D7366UL, 0xBFE0C152382D7366UL),
                (0x3FEF333333333333UL, 0x3FCCAE7FBB1B499AUL, 0x3FF58C2B5CE0C3E5UL),
                (0xBFEF5C28F5C28F5CUL, 0x400787B22CE3F590UL, 0xBFF5ED690583BE07UL),
                (0x3E112E0BE826D695UL, 0x3FF921FB53FF74E9UL, 0x3E112E0BE826D695UL),
                (0xBFD3333333333333UL, 0x3FFE0200BBC96AD8UL, 0xBFD380159E14F6FFUL),
                (0x3FE8000000000000UL, 0x3FE720A392C1D955UL, 0x3FEB235315C680DCUL),
                (0x0000000000000000UL, 0x3FF921FB54442D18UL, 0x0000000000000000UL),
        };

        [Test]
        public void AcosAsinMatchV8()
        {
            var ck = new Checks();
            foreach (var (xb, ab, sb) in ACOS)
            {
                var x = BitConverter.Int64BitsToDouble((long)xb);
                double a = acos(x), s = asin(x);
                ck.That((ulong)BitConverter.DoubleToInt64Bits(a) == ab, $"acos({x:R}) = {a:R}, want {BitConverter.Int64BitsToDouble((long)ab):R}");
                ck.That((ulong)BitConverter.DoubleToInt64Bits(s) == sb, $"asin({x:R}) = {s:R}, want {BitConverter.Int64BitsToDouble((long)sb):R}");
            }
            ck.Done();
        }

        /// <summary>Math.atan as Node 24 (V8, fdlibm) gives it: x, atan(x) as bit patterns. The first 20 are inputs where the C
        /// library (Math.Atan) differs in the last bit.</summary>
        private static readonly (ulong x, ulong atan)[] ATAN =
        {
                (0xBFEBC5C5245B0664UL, 0xBFE6DF8F26355A84UL),
                (0x40340B24823C70A8UL, 0x3FF855CBB9430206UL),
                (0x404645B251638588UL, 0x3FF8C60B51B3C1DCUL),
                (0x400047D4FE1F5522UL, 0x3FF1D337494C58BAUL),
                (0xC00B9ACA9DB2E200UL, 0xBFF49E966D69EA78UL),
                (0xC04DDDE25A54FE6CUL, 0xBFF8DD6AB92CCAC2UL),
                (0xBFD9BA6CCE9AEA80UL, 0xBFD8767E8E1F8614UL),
                (0x3FCA99180D36DFD4UL, 0x3FCA398D757DE02AUL),
                (0x40070FDFAAC5A5D0UL, 0x3FF3CA515C101AB6UL),
                (0xBFE86BF6C1819868UL, 0xBFE4DC38D55731E6UL),
                (0x400315968B013D80UL, 0x3FF2C81C78161C0EUL),
                (0xBFC159F4867D6C20UL, 0xBFC13F0B00E1E294UL),
                (0xBFECDBEB8CD25AECUL, 0xBFE77B913B0F00E6UL),
                (0xBFD89FCC0EC86002UL, 0xBFD781BE5B3D105CUL),
                (0xC03290D38707AD44UL, 0xBFF84592BB2314D0UL),
                (0xBFD670AB694FC4A2UL, 0xBFD5953A2FFB7AA6UL),
                (0x40205322DC36F160UL, 0x3FF72EA7C47AA18AUL),
                (0x400421F79BFE2E9EUL, 0x3FF314BE9E2F8BC4UL),
                (0xC0039925C5BC028CUL, 0xBFF2EE8E1528C0DEUL),
                (0x3FC596D98BA4F6E0UL, 0x3FC563511DA3BA2CUL),
                (0x0000000000000000UL, 0x0000000000000000UL),
                (0x3D719799812DEA11UL, 0x3D719799812DEA11UL),
                (0x3FF0000000000000UL, 0x3FE921FB54442D18UL),
                (0xBFF0000000000000UL, 0xBFE921FB54442D18UL),
                (0x3FDC000000000000UL, 0x3FDA64EEC3CC23FDUL),
                (0x3FF3000000000000UL, 0x3FEBDE70ED439FE7UL),
                (0x4003800000000000UL, 0x3FF2E75728833A54UL),
                (0xC003800000000000UL, 0xBFF2E75728833A54UL),
                (0x7E37E43C8800759CUL, 0x3FF921FB54442D18UL),
                (0xBFE6666666666666UL, 0xBFE38B112D7BD4ADUL),
        };

        [Test]
        public void AtanMatchesV8()
        {
            var ck = new Checks();
            foreach (var (xb, ab) in ATAN)
            {
                var x = BitConverter.Int64BitsToDouble((long)xb);
                var a = atan(x);
                ck.That((ulong)BitConverter.DoubleToInt64Bits(a) == ab, $"atan({x:R}) = {a:R}, want {BitConverter.Int64BitsToDouble((long)ab):R}");
            }
            ck.Done();
        }

        /// <summary>Math.tan as Node (V8, fdlibm) gives it: x, tan(x) as bit patterns. The first 24 are inputs where the C
        /// library (Math.Tan) differs in the last bit; the rest are edges (zero, tiny, near pi/4 and pi/2, past 3pi/4).</summary>
        private static readonly (ulong x, ulong tan)[] TAN =
        {
                (0x3FE5C60D9999999AUL, 0x3FE9E65557FCE228UL),
                (0x3FE85D099999999AUL, 0x3FEE7F494A53B7F6UL),
                (0xBFE5A780CCCCCCCDUL, 0xBFE9B3EC3A3479D2UL),
                (0x408885AA17A00000UL, 0xBFEA6AACF8DBA204UL),
                (0xBFE31D1C66666667UL, 0xBFE5C414A6AA0E80UL),
                (0x4089184C2DA00000UL, 0xC0053C785D8B40B1UL),
                (0xBFE59DE79999999AUL, 0xBFE9A4258F63A970UL),
                (0xC08B5B41FC000000UL, 0x3FFF36DE5A8D85CFUL),
                (0x40576B3D40000000UL, 0xBFE49BE2A73210FAUL),
                (0x400E6D2A40000000UL, 0x3FE8EC55C9EE2FC2UL),
                (0x408306B04D200000UL, 0xBFE7793F625BEB0AUL),
                (0x3FE102C39999999AUL, 0x3FE2D15118D29E10UL),
                (0x40724934AC000000UL, 0x3FDB9B59818862CBUL),
                (0x3FE7690CCCCCCCCDUL, 0x3FECBA691409211EUL),
                (0x3FE4314400000000UL, 0x3FE761A363C3D8CEUL),
                (0xBFE5CF6F33333334UL, 0xBFE9F5DFDC464550UL),
                (0x3FDA2B54CCCCCCCDUL, 0x3FDBBB7A795EE4D6UL),
                (0x408627E3E8000000UL, 0xBFF9AEF1C2C9CA03UL),
                (0xC080CBB884000000UL, 0xBFD087948839A220UL),
                (0xC067DDA650000000UL, 0x3FEB89CF799CC43AUL),
                (0xBFE23F519999999AUL, 0xBFE48577234B4F5CUL),
                (0x3FB2D40000000000UL, 0x3FB2DCB5ABA44FD1UL),
                (0x3FC9754F9999999AUL, 0x3FC9CCA1742043CAUL),
                (0xC0640363E4000000UL, 0x3FBDA4BEFC8F39DAUL),
                (0x0000000000000000UL, 0x0000000000000000UL),
                (0x3DDB7CDFD9D7BDBBUL, 0x3DDB7CDFD9D7BDBBUL),
                (0xBDDB7CDFD9D7BDBBUL, 0xBDDB7CDFD9D7BDBBUL),
                (0x3FE6666666666666UL, 0x3FEAF406C2FC78AEUL),
                (0xBFE6666666666666UL, 0xBFEAF406C2FC78AEUL),
                (0x3FF921FB54442D18UL, 0x434D02967C31CDB5UL),
                (0x4008000000000000UL, 0xBFC23EF71254B86FUL),
                (0xC008000000000000UL, 0x3FC23EF71254B86FUL),
                (0x4002E147AE147AE1UL, 0xBFEFC1E2F84221F4UL),
                (0x4059000000000000UL, 0xBFE2CA74D62B5D38UL),
                (0xC0934A0000000000UL, 0x3FC2CF7F008A6A32UL),
                (0x3FCAE147AE147AE1UL, 0x3FCB48406A01A8B4UL),
        };

        [Test]
        public void TanMatchesV8()
        {
            var ck = new Checks();
            foreach (var (xb, tb) in TAN)
            {
                var x = BitConverter.Int64BitsToDouble((long)xb);
                var v = tan(x);
                ck.That((ulong)BitConverter.DoubleToInt64Bits(v) == tb, $"tan({x:R}) = {v:R}, want {BitConverter.Int64BitsToDouble((long)tb):R}");
            }
            ck.Done();
        }

        /// <summary>Math.log as Node (V8, fdlibm) gives it: x, log(x) as bit patterns. The first 24 are inputs where the C
        /// library (Math.Log) differs in the last bit; the rest are edges (zero, one, near one, subnormals, the largest double).</summary>
        private static readonly (ulong x, ulong log)[] LOG =
        {
                (0x4007E6B180000000UL, 0x3FF183028F55532CUL),
                (0x3FE670EF80000000UL, 0xBFD6B5B036DF1400UL),
                (0x4002E6DA08000000UL, 0x3FEB839815745C5CUL),
                (0x4004E94E80000000UL, 0x3FEEBF4A05D1B2EEUL),
                (0x3FF6941F18000000UL, 0x3FD60AE03703AF36UL),
                (0x3FF6711080000000UL, 0x3FD5A733E3B0FADEUL),
                (0x3FFA987835000000UL, 0x3FE042D15CF8CD50UL),
                (0x40034DEC88000000UL, 0x3FEC304258E12D74UL),
                (0x3FF95DAE80000000UL, 0x3FDD7E0DF91A3C70UL),
                (0x3FD908BA00000000UL, 0xBFEE096087A7C3C8UL),
                (0x4003D39A30000000UL, 0x3FED0AE855FCF8F2UL),
                (0x3FD9203C60000000UL, 0xBFEDEB61934CE87AUL),
                (0x3FED48C700000000UL, 0xBFB6B40C822E3A1BUL),
                (0x3FF4D2DC00000000UL, 0x3FD0DD35B1807090UL),
                (0x400658BB00000000UL, 0x3FF06F8BA79464A6UL),
                (0x3FF3F28118000000UL, 0x3FCC397B2FD5288EUL),
                (0x4001393EE0000000UL, 0x3FE889F3D626952EUL),
                (0x4002CF67E0000000UL, 0x3FEB5BCDF42D264CUL),
                (0x3FFCB9A5C0000000UL, 0x3FE2B9D70EEA5102UL),
                (0x3FFADE37C0000000UL, 0x3FE0964FFBD607C0UL),
                (0x4003BCA5F0000000UL, 0x3FECE5C695495E1CUL),
                (0x400181D030000000UL, 0x3FE90FADF12D87C0UL),
                (0x3FD7AD03E0000000UL, 0xBFEFD25A8FA06F14UL),
                (0x4007CABBEC000000UL, 0x3FF170401FF473DEUL),
                (0x0000000000000000UL, 0xFFF0000000000000UL),
                (0x3FF0000000000000UL, 0x0000000000000000UL),
                (0x4000000000000000UL, 0x3FE62E42FEFA39EFUL),
                (0x3FE0000000000000UL, 0xBFE62E42FEFA39EFUL),
                (0x4008000000000000UL, 0x3FF193EA7AAD030AUL),
                (0x4005BF0A8B145769UL, 0x3FF0000000000000UL),
                (0x3F947AE147AE147BUL, 0xC00F4BD2B7AC1BAFUL),
                (0x3FE999999999999AUL, 0xBFCC8FF7C79A9A20UL),
                (0x3FC70A3D70A3D70AUL, 0xBFFB6FD079FE314AUL),
                (0x3FF000001AD7F29BUL, 0x3E7AD7F2847B6492UL),
                (0x3FEFFFFFCA501ACBUL, 0xBE7AD7F2B1049B9FUL),
                (0x000012688B70E62BUL, 0xC0864E69394D9508UL),
                (0x0000000000000001UL, 0xC0874385446D71C3UL),
                (0x01A56E1FC2F8F359UL, 0xC085963447F87FB5UL),
                (0x7E37E43C8800759CUL, 0x4085963447F87FB5UL),
                (0x7FEFFFFFFFFFFFFFUL, 0x40862E42FEFA39EFUL),
        };

        [Test]
        public void LogMatchesV8()
        {
            var ck = new Checks();
            foreach (var (xb, lb) in LOG)
            {
                var x = BitConverter.Int64BitsToDouble((long)xb);
                var v = log(x);
                ck.That((ulong)BitConverter.DoubleToInt64Bits(v) == lb, $"log({x:R}) = {v:R}, want {BitConverter.Int64BitsToDouble((long)lb):R}");
            }
            ck.Done();
        }

        /// <summary>Math.sin and Math.cos as Node (V8, fdlibm) gives them: x, sin(x), cos(x) as bit patterns.
        /// The first 24 are inputs where glibc 2.41 (Math.Sin/Cos) differs in the last bit; the rest are edges and effect cases.</summary>
        private static readonly (ulong x, ulong s, ulong c)[] SINCOS =
        {
                (0xC03B5EADF66760C7UL, 0xBFE927D2B925A071UL, 0xBFE3C75A538D93EAUL),
                (0xC03B310B7B98B98BUL, 0xBFEC43993090527FUL, 0xBFDE0271390A3A9AUL),
                (0xC03AFC63B2D1A9CFUL, 0xBFEEBB9AB548AA82UL, 0xBFD1D4F048B8C838UL),
                (0xC03A6FF99B697FDAUL, 0xBFEEDF98E4BF3F94UL, 0x3FD0D51128B3E10EUL),
                (0xC03A6571A674E31BUL, 0xBFEE804DFA43B634UL, 0x3FD35B7FD0B0FE60UL),
                (0xC03A4CDF158F755DUL, 0xBFED6EE57D0FE2A2UL, 0x3FD91D5EB83D90F5UL),
                (0xC03A2641E8B936A0UL, 0xBFEB364A7A8F9880UL, 0x3FE0D6698FE20772UL),
                (0xC03A18374CC865A1UL, 0xBFEA3F827E9A4A99UL, 0x3FE24DD5D894AE5EUL),
                (0xC03A032762DF2C23UL, 0xBFE8A7B13CF003B7UL, 0x3FE46633F5CF193EUL),
                (0xC039FC2214E6C3A4UL, 0xBFE8161E9C9B0060UL, 0x3FE5115052DC5BBEUL),
                (0xC039D9078F0CB926UL, 0xBFE4FB017384DF93UL, 0x3FE8298F8EF78080UL),
                (0xC03984C7E767D32DUL, 0xBFD81757762893E6UL, 0x3FEDA574AA9DA5DFUL),
                (0xC0398145406B9EEEUL, 0xBFD746A13FCE0720UL, 0x3FEDCF06774F87C2UL),
                (0xC03976BD4B77022EUL, 0xBFD4CDEE2B907DA1UL, 0x3FEE43184FF07DECUL),
                (0xC03902E5C4F445F8UL, 0x3FBF020541E96AE1UL, 0x3FEFC3AF53B68B0BUL),
                (0xC0386F765F93B384UL, 0x3FE48CC105FFA880UL, 0x3FE88798AFE743E5UL),
                (0xC03856E3CEAE45C6UL, 0x3FE6CE5E65836C36UL, 0x3FE6728129ECEDEBUL),
                (0xC0383ACE96CCA3C8UL, 0x3FE920655A165ACBUL, 0x3FE3D0C8F0F0BC1AUL),
                (0xC0383046A1D80709UL, 0x3FE9EB93149FB108UL, 0x3FE2C3F54E1F193EUL),
                (0xC038143169F6650BUL, 0x3FEBD19EF1E42088UL, 0x3FDFA140FDB2DE72UL),
                (0xC0380626CE05940CUL, 0x3FECA4DD486B8D4EUL, 0x3FDC883C46B84794UL),
                (0xC0375DA77EBBC81AUL, 0x3FEF62FA9FB75F6FUL, 0xBFC8F0F3F1B2A462UL),
                (0xC0372C825CF0EC9EUL, 0x3FED9ED194067AF4UL, 0xBFD837E94C485CDCUL),
                (0xC0370967D716E221UL, 0x3FEBAFE52EE6E1D5UL, 0xBFE00B625AF328D6UL),
                (0x0000000000000000UL, 0x0000000000000000UL, 0x3FF0000000000000UL),
                (0x8000000000000000UL, 0x8000000000000000UL, 0x3FF0000000000000UL),
                (0x3DDB7CDFD9D7BDBBUL, 0x3DDB7CDFD9D7BDBBUL, 0x3FF0000000000000UL),
                (0xBDDB7CDFD9D7BDBBUL, 0xBDDB7CDFD9D7BDBBUL, 0x3FF0000000000000UL),
                (0x3FE921FB54442D18UL, 0x3FE6A09E667F3BCCUL, 0x3FE6A09E667F3BCDUL),
                (0x3FF921FB54442D18UL, 0x3FF0000000000000UL, 0x3C91A62633145C07UL),
                (0x400921FB54442D18UL, 0x3CA1A62633145C07UL, 0xBFF0000000000000UL),
                (0xBFF921FB54442D18UL, 0xBFF0000000000000UL, 0x3C91A62633145C07UL),
                (0x4059000000000000UL, 0xBFE03425B78C4DB8UL, 0x3FEB981DBF665FDFUL),
                (0xC0C81CD6E631F8A1UL, 0x3FE68298A1CEC146UL, 0x3FE6BE7C89FE4A8EUL),
                (0x401120B812FE30C3UL, 0xBFED14C14BA12EB5UL, 0xBFDAB483F8B68651UL),
                (0x400EFE5733903642UL, 0xBFE566D4E1B89090UL, 0xBFE7CA4298DFF4AFUL),
        };

        [Test]
        public void SinCosMatchV8()
        {
            var ck = new Checks();
            foreach (var (xb, sb, cb) in SINCOS)
            {
                var x = BitConverter.Int64BitsToDouble((long)xb);
                double sv = sin(x), cv = cos(x);
                ck.That((ulong)BitConverter.DoubleToInt64Bits(sv) == sb, $"sin({x:R}) = {sv:R}, want {BitConverter.Int64BitsToDouble((long)sb):R}");
                ck.That((ulong)BitConverter.DoubleToInt64Bits(cv) == cb, $"cos({x:R}) = {cv:R}, want {BitConverter.Int64BitsToDouble((long)cb):R}");
            }
            ck.Done();
        }

        [Test]
        public void PowMatchesNode24()
        {
            double u = 3.568913279434959 / (3.6 + 0.50905922947956 * 3);
            Assert.That(BitConverter.DoubleToInt64Bits(pow(u, 2)), Is.EqualTo(BitConverter.DoubleToInt64Bits(u * u)));
            Assert.That(BitConverter.DoubleToInt64Bits(pow(-0.0, 0.5)), Is.EqualTo(0L));
            Assert.That(double.IsNaN(pow(1, double.PositiveInfinity)), Is.True);
        }

        /// <summary>Math.cbrt as Node 24 (V8) gives it: x, cbrt(x) as bit patterns, subnormals included.</summary>
        private static readonly (ulong x, ulong cbrt)[] CBRT =
        {
                (0x3F50624DD2F1A9FCUL, 0x3FB999999999999AUL),
                (0x3FE0000000000000UL, 0x3FE965FEA53D6E3DUL),
                (0x4000000000000000UL, 0x3FF428A2F98D728BUL),
                (0x403B000000000000UL, 0x4008000000000000UL),
                (0xC020000000000000UL, 0xC000000000000000UL),
                (0x01A56E1FC2F8F359UL, 0x2B2BFF2EE48E0530UL),
                (0x00003CBF65C15DF5UL, 0x2A83CFB1DB8F30C7UL),
                (0x40FE240C9FBE76C9UL, 0x4048E58DAB7DA808UL),
                (0xBFE8000000000000UL, 0xBFED12ED0AF1A27FUL),
                (0x3FEFFF2E48E8A71EUL, 0x3FEFFFBA17B4D51FUL),
                (0x401E000000000000UL, 0x3FFF51A62037E955UL),
                (0xC03F666666666666UL, 0xC0093D19BF8443CEUL),
        };

        [Test]
        public void CbrtMatchesV8()
        {
            var ck = new Checks();
            foreach (var (xb, cb) in CBRT)
            {
                var x = BitConverter.Int64BitsToDouble((long)xb);
                var c = cbrt(x);
                ck.That((ulong)BitConverter.DoubleToInt64Bits(c) == cb, $"cbrt({x:R}) = {c:R}, want {BitConverter.Int64BitsToDouble((long)cb):R}");
            }
            ck.Done();
        }

        [Test]
        public void Hash()
        {
            var ck = new Checks();
            foreach (var c in Core["hash"])
            {
                var a = ((JArray)c["a"]).Select(D).ToArray();
                uint v;
                switch (a.Length)
                {
                    case 1: v = hash(a[0]); break;
                    case 2: v = hash(a[0], a[1]); break;
                    case 5: v = hash(a[0], a[1], a[2], a[3], a[4]); break;
                    case 6: v = hash(a[0], a[1], a[2], a[3], a[4], a[5]); break;
                    default: v = hash(a); break;
                }
                var want = (uint)(long)c["v"];
                ck.That(v == want, $"hash({string.Join(", ", a.Select(Show))}) = {v}, want {want}");
            }
            ck.Done();
        }

        [Test]
        public void Rand()
        {
            var ck = new Checks();
            foreach (var c in Core["rand"])
            {
                var a = ((JArray)c["a"]).Select(D).ToArray();
                var v = rand(a[0], a[1], a[2]);
                ck.That(Same(v, D(c["v"])), $"rand({string.Join(", ", a.Select(Show))}) = {Show(v)}, want {Show(D(c["v"]))}");
            }
            ck.Done();
        }

        [Test]
        public void RngStream()
        {
            var ck = new Checks();
            foreach (var c in Core["rng"])
            {
                var seed = D(c["seed"]);
                var r = new Rng(seed);
                var ok = true;
                foreach (var x in c["seq"])
                {
                    if (!Same(r.next(), D(x))) ok = false;
                }
                ck.That(ok, $"Rng({Show(seed)}) sequence");
                ck.That(Same(r.range(-3, 9), D(c["range"])), $"Rng({Show(seed)}).range");
                ck.That(r.Int(2, 11) == I(c["int"]), $"Rng({Show(seed)}).int");
                ck.That(r.chance(0.4) == (bool)c["chance"], $"Rng({Show(seed)}).chance");
                ck.That(r.sign() == I(c["sign"]), $"Rng({Show(seed)}).sign");
                ck.That(Same(r.gauss(), D(c["gauss"])), $"Rng({Show(seed)}).gauss");
                ck.That(r.pick(new[] { 10, 20, 30, 40, 50 }) == I(c["pick"]), $"Rng({Show(seed)}).pick");
            }
            ck.Done();
        }

        [Test]
        public void Noise()
        {
            var ck = new Checks();
            foreach (var c in Core["noise"])
            {
                var a = c["a"];
                ck.That(Same(noise(D(a[0]), D(a[1])), D(c["v"])), $"noise({Show(D(a[0]))}, {Show(D(a[1]))})");
            }
            foreach (var c in Core["noise2"])
            {
                var a = c["a"];
                ck.That(Same(noise2(D(a[0]), D(a[1]), D(a[2])), D(c["v"])), $"noise2({Show(D(a[0]))}, {Show(D(a[1]))}, {Show(D(a[2]))})");
            }
            foreach (var c in Core["fbm"])
            {
                var a = c["a"];
                ck.That(Same(fbm(D(a[0]), D(a[1]), D(a[2]), D(a[3])), D(c["v"])), $"fbm({Show(D(a[0]))}, {Show(D(a[1]))})");
            }
            foreach (var c in Core["tile"])
            {
                var a = c["a"];
                ck.That(Same(tileNoise(D(a[0]), D(a[1]), D(a[2]), D(a[3]), D(a[4])), D(c["v"])), $"tileNoise({Show(D(a[0]))}, {Show(D(a[1]))})");
                ck.That(Same(tileFbm(D(a[0]), D(a[1]), D(a[2]), D(a[3]), D(a[4]), 3), D(c["f"])), $"tileFbm({Show(D(a[0]))}, {Show(D(a[1]))})");
            }
            foreach (var c in Core["loop"])
            {
                var a = c["a"];
                // cos/sin feed the lattice coordinates: the C library may differ from V8 in the last bit there
                ck.That(Ulp(loopNoise(D(a[0]), D(a[1]), D(a[2])), D(c["v"])), $"loopNoise({Show(D(a[0]))})");
            }
            ck.Done();
        }

        [Test]
        public void HypotAndRound()
        {
            var ck = new Checks();
            foreach (var c in Core["hypot"])
            {
                var a = c["a"];
                var a3 = c["a3"];
                var v = hypot(D(a[0]), D(a[1]));
                ck.That(Same(v, D(c["v"])), $"hypot({Show(D(a[0]))}, {Show(D(a[1]))}) = {Show(v)}, want {Show(D(c["v"]))}");
                ck.That(Same(hypot(D(a3[0]), D(a3[1]), D(a3[2])), D(c["v3"])), $"hypot3({Show(D(a3[0]))}, {Show(D(a3[1]))}, {Show(D(a3[2]))})");
            }
            foreach (var c in Core["round"])
            {
                var a = D(c["a"]);
                ck.That(Same(round(a), D(c["v"])), $"round({Show(a)}) = {Show(round(a))}, want {Show(D(c["v"]))}");
            }
            ck.Done();
        }

        [Test]
        public void Colors()
        {
            var ck = new Checks();
            var R = ramp(PAL.fire);
            var i = 0;
            foreach (var c in Core["color"])
            {
                var t = D(c["t"]);
                ck.That(fit(PAL.ice, 5).SequenceEqual(Ints(c["fit5"])), "fit5");
                ck.That(fit(PAL.ice, 11).SequenceEqual(Ints(c["fit11"])), "fit11");
                ck.That(at(R, t) == I(c["at"]), $"at({Show(t)})");
                ck.That(blend(R, t) == I(c["blend"]), $"blend({Show(t)})");
                ck.That(mix(R[1], R[6], t) == I(c["mix"]), $"mix({Show(t)})");
                ck.That(scale(R[4], 0.3 + t * 2) == I(c["scale"]), $"scale({Show(t)})");
                ck.That(Same(luma(R[i % R.Length]), D(c["luma"])), "luma");
                ck.That(hex(PAL.candy[i % 7]) == I(c["hex"]), "hex");
                i++;
            }
            ck.That(WHITE == -1, "WHITE");
            ck.That(toHex(hex("#a1B2c3")) == "#a1b2c3", "toHex");
            ck.That(hex("#abc") == hex("#aabbcc"), "hex #rgb");
            ck.Done();
        }

        [Test]
        public void Easing()
        {
            var ck = new Checks();
            foreach (var c in Core["ease"])
            {
                var name = (string)c["name"];
                var t = D(c["t"]);
                var v = ease.byName[name](t);
                ck.That(Ulp(v, D(c["v"])), $"ease.{name}({Show(t)}) = {Show(v)}, want {Show(D(c["v"]))}");
            }
            ck.Done();
        }

        [Test]
        public void ExpBitExact()
        {
            var ck = new Checks();
            foreach (var c in Core["exp"])
            {
                var x = D(c["x"]);
                var want = D(c["v"]);
                // subnormal results (x below about -708) aren't matched bit for bit: they're 1e-308 and smaller
                var exponent = (BitConverter.DoubleToInt64Bits(want) >> 52) & 0x7ff;
                if (exponent == 0 && want != 0) continue;
                var v = exp(x);
                ck.That(Same(v, want), $"exp({Show(x)}) = {Show(v)}, want {Show(want)}");
            }
            ck.Done();
        }

        [Test]
        public void Cbrt()
        {
            var ck = new Checks();
            foreach (var x in new[] { 0.0, -0.0, 1, -1, 8, -27, 0.001, 2, 3, 1e-310, 1e300, double.PositiveInfinity, double.NaN })
            {
                var v = cbrt(x);
                ck.That(Ulp(v, Math.Cbrt(x)) || (double.IsNaN(v) && double.IsNaN(x)), $"cbrt({Show(x)}) = {Show(v)}");
            }
            ck.Done();
        }

        private sealed class Item
        {
            public int k;
            public int i;
        }

        [Test]
        public void SortLikeV8()
        {
            var ck = new Checks();
            foreach (var c in Core["sort"])
            {
                var n = I(c["n"]);
                var keys = Ints(c["keys"]);
                var list = new List<Item>();
                for (var q = 0; q < keys.Length; q++) list.Add(new Item { k = keys[q], i = q });
                var byK = sort(new List<Item>(list), (a, b) => a.k - b.k).Select(o => o.i).ToArray();
                ck.That(byK.SequenceEqual(Ints(c["byK"])), $"sort by key, n = {n}");
                var S = new Rng(n);
                var shuffled = sort(new List<Item>(list), (a, b) => S.next() - 0.5).Select(o => o.i).ToArray();
                ck.That(shuffled.SequenceEqual(Ints(c["shuffled"])), $"shuffle sort, n = {n}");
                ck.That(S.s == (uint)(long)c["draws"], $"shuffle sort draws, n = {n}");
            }
            ck.Done();
        }

        [Test]
        public void JsNumberConversions()
        {
            var ck = new Checks();
            ck.That(i32(4294967295) == -1, "i32(2^32-1)");
            ck.That(i32(-2147483649) == 2147483647, "i32(-2^31-1)");
            ck.That(i32(2.9) == 2 && i32(-2.9) == -2, "i32 truncates");
            ck.That(i32(double.NaN) == 0 && i32(double.PositiveInfinity) == 0, "i32 NaN/inf");
            ck.That(u32(-1) == 4294967295u, "u32(-1)");
            ck.That(u32(1e20) == (uint)(1e20 % 4294967296.0), "u32(1e20)");
            ck.That(imul(0xffffffff, 5) == -5, "imul");
            ck.That(Same(round(-2.5), -2) && Same(round(2.5), 3) && Same(round(0.49999999999999994), 0), "round halves");
            ck.That(Same(wrap(-1, 3), 2) && Same(wrap(7.5, 3), 1.5), "wrap");
            ck.Done();
        }
    }
}

using UnityEngine.Localization.Settings;

namespace HotAirBalloon;

// Every word the mod shows, in the player's own game language (English when the game's language is not here).
static class Lang
{
    public const int Title = 0, Board = 1, StepOut = 2, Light = 3, PutOut = 4, NeedLighter = 5, AddFuel = 6, Throw = 7, Pull = 8,
        ClimbDown = 9, Patch = 10, TakeBurner = 11, Blast = 12, Vent = 13, Turn = 14, JumpOff = 15, NoFuel = 16;

    static readonly Dictionary<string, string[]> Packs = new()
    {
        ["en"] = new[] { "Hot Air Balloon", "Climb in", "Step out", "Light the burner", "Put out the burner", "needs a lighter", "Add fuel", "Throw the rope", "Pull up the rope", "Climb down the rope", "Patch a hole", "Take the burner", "Burner (rise)", "Vent (sink)", "Turn", "Jump off", "no fuel" },
        ["es"] = new[] { "Globo aerostático", "Subir", "Bajar", "Encender el quemador", "Apagar el quemador", "hace falta un mechero", "Añadir combustible", "Lanzar la cuerda", "Recoger la cuerda", "Bajar por la cuerda", "Remendar un agujero", "Tomar el quemador", "Quemador (subir)", "Válvula (bajar)", "Girar", "Saltar", "sin combustible" },
        ["de"] = new[] { "Heißluftballon", "Einsteigen", "Aussteigen", "Brenner anzünden", "Brenner löschen", "braucht ein Feuerzeug", "Brennstoff nachfüllen", "Seil auswerfen", "Seil einholen", "Am Seil hinunterklettern", "Ein Loch flicken", "Den Brenner übernehmen", "Brenner (steigen)", "Ventil (sinken)", "Drehen", "Abspringen", "kein Brennstoff" },
        ["fr"] = new[] { "Montgolfière", "Monter à bord", "Descendre", "Allumer le brûleur", "Éteindre le brûleur", "il faut un briquet", "Ajouter du combustible", "Lancer la corde", "Remonter la corde", "Descendre par la corde", "Rapiécer un trou", "Prendre le brûleur", "Brûleur (monter)", "Soupape (descendre)", "Tourner", "Sauter", "plus de combustible" },
        ["it"] = new[] { "Mongolfiera", "Sali a bordo", "Scendi", "Accendi il bruciatore", "Spegni il bruciatore", "serve un accendino", "Aggiungi combustibile", "Lancia la corda", "Ritira la corda", "Scendi dalla corda", "Rattoppa un buco", "Prendi il bruciatore", "Bruciatore (sali)", "Valvola (scendi)", "Gira", "Salta giù", "niente combustibile" },
        ["pt"] = new[] { "Balão de ar quente", "Subir a bordo", "Descer", "Acender o queimador", "Apagar o queimador", "precisa de um isqueiro", "Adicionar combustível", "Lançar a corda", "Recolher a corda", "Descer pela corda", "Remendar um furo", "Assumir o queimador", "Queimador (subir)", "Válvula (descer)", "Virar", "Saltar", "sem combustível" },
        ["ru"] = new[] { "Воздушный шар", "Забраться", "Выйти", "Зажечь горелку", "Потушить горелку", "нужна зажигалка", "Залить топливо", "Сбросить верёвку", "Поднять верёвку", "Спуститься по верёвке", "Залатать дыру", "Встать к горелке", "Горелка (вверх)", "Клапан (вниз)", "Поворот", "Спрыгнуть", "нет топлива" },
        ["pl"] = new[] { "Balon na ogrzane powietrze", "Wejdź do kosza", "Wyjdź", "Zapal palnik", "Zgaś palnik", "potrzebna zapalniczka", "Dolej paliwa", "Zrzuć linę", "Wciągnij linę", "Zejdź po linie", "Załataj dziurę", "Przejmij palnik", "Palnik (w górę)", "Zawór (w dół)", "Obrót", "Wyskocz", "brak paliwa" },
        ["ja"] = new[] { "熱気球", "乗り込む", "降りる", "バーナーに点火", "バーナーを消す", "ライターが必要", "燃料を足す", "ロープを投げる", "ロープを引き上げる", "ロープを降りる", "穴をふさぐ", "バーナーを担当", "バーナー（上昇）", "排気弁（下降）", "旋回", "飛び降りる", "燃料切れ" },
        ["ko"] = new[] { "열기구", "타기", "내리기", "버너 점화", "버너 끄기", "라이터가 필요함", "연료 넣기", "밧줄 던지기", "밧줄 끌어올리기", "밧줄 타고 내려가기", "구멍 때우기", "버너 맡기", "버너 (상승)", "배기 밸브 (하강)", "회전", "뛰어내리기", "연료 없음" },
        ["zh"] = new[] { "热气球", "登上", "下来", "点燃燃烧器", "熄灭燃烧器", "需要打火机", "添加燃料", "抛下绳索", "收起绳索", "顺绳爬下", "修补破洞", "接手燃烧器", "燃烧器（上升）", "排气阀（下降）", "转向", "跳下", "没有燃料" },
        ["zh-Hant"] = new[] { "熱氣球", "登上", "下來", "點燃燃燒器", "熄滅燃燒器", "需要打火機", "添加燃料", "拋下繩索", "收起繩索", "順繩爬下", "修補破洞", "接手燃燒器", "燃燒器（上升）", "排氣閥（下降）", "轉向", "跳下", "沒有燃料" },
        ["tr"] = new[] { "Sıcak hava balonu", "Bin", "İn", "Brülörü yak", "Brülörü söndür", "çakmak gerekli", "Yakıt ekle", "Halatı at", "Halatı çek", "Halattan in", "Bir deliği yamala", "Brülörü devral", "Brülör (yüksel)", "Supap (alçal)", "Dön", "Atla", "yakıt yok" },
        ["cs"] = new[] { "Horkovzdušný balón", "Nastoupit", "Vystoupit", "Zapálit hořák", "Zhasnout hořák", "chybí zapalovač", "Doplnit palivo", "Hodit lano", "Vytáhnout lano", "Slézt po laně", "Zalepit díru", "Převzít hořák", "Hořák (stoupat)", "Ventil (klesat)", "Otáčet", "Vyskočit", "žádné palivo" },
        ["sv"] = new[] { "Luftballong", "Kliv i", "Kliv ur", "Tänd brännaren", "Släck brännaren", "kräver en tändare", "Fyll på bränsle", "Kasta ut repet", "Dra upp repet", "Klättra ner för repet", "Laga ett hål", "Ta över brännaren", "Brännare (stig)", "Ventil (sjunk)", "Sväng", "Hoppa av", "inget bränsle" },
        ["fi"] = new[] { "Kuumailmapallo", "Nouse kyytiin", "Astu ulos", "Sytytä poltin", "Sammuta poltin", "tarvitaan sytytin", "Lisää polttoainetta", "Heitä köysi", "Vedä köysi ylös", "Laskeudu köyttä pitkin", "Paikkaa reikä", "Ota poltin", "Poltin (nouse)", "Venttiili (laske)", "Käänny", "Hyppää", "ei polttoainetta" },
    };

    static string[] _cached;
    static string _cachedCode;

    public static string[] Current
    {
        get
        {
            string code;
            try { code = LocalizationSettings.SelectedLocale?.Identifier.Code ?? "en"; }
            catch { code = "en"; }
            if (code == _cachedCode && _cached != null) return _cached;
            _cachedCode = code;
            var key = code.StartsWith("zh") && (code.Contains("Hant") || code.EndsWith("TW") || code.EndsWith("HK")) ? "zh-Hant" : code.Split('-')[0];
            return _cached = Packs.TryGetValue(code, out var p) || Packs.TryGetValue(key, out p) ? p : Packs["en"];
        }
    }

    public static string T(int i)
    {
        var p = Current;
        return i < p.Length ? p[i] : Packs["en"][i];
    }
}

(() => {
  "use strict";

  /* =====================================================================
     1792 Historical Dataset (sourced from ottoman_1792_politics.json & YonetimState.cs)
     ===================================================================== */
  const STANCE_META = {
    reform:  { accent: "#62b09e", css: "st-teal",  label: "Güçlü Reformcu" },
    synth:   { accent: "#62b09e", css: "st-teal",  label: "Sentezci Reformcu" },
    support: { accent: "#62b09e", css: "st-teal",  label: "Ilımlı Destekçi" },
    partial: { accent: "#62b09e", css: "st-teal",  label: "Kısmi Destekçi" },
    trad:    { accent: "#d4a657", css: "st-amber", label: "Gelenekçi" },
    oppose:  { accent: "#d0665c", css: "st-red",   label: "Reforma Muhalif" },
    neutral: { accent: "#938b7d", css: "st-muted", label: "Etkisiz" }
  };

  const SULTAN = {
    id: "sultan",
    isSultan: true,
    role: "Padişah",
    title: "Sultan III. Selim Han",
    name: "III. Selim",
    faction: "Saray ve Hânedan",
    factionId: "palace",
    stanceText: "Islahatı destekliyor",
    stanceCss: "st-teal",
    competence: 78,
    reform: 88,
    loyalty: 100,
    reignStart: "1789",
    duty: "Telhisi okur, hatt-ı hümâyûn ile son sözü söyler. Bâb-ı Âli ve Dîvân atamalarını bizzat tasdik eder.",
    bio: "28. Osmanlı padişahıdır. 1789’da tahta çıkmış, Yaş Antlaşması’nın hemen ardından devlet ricâlinden kapsamlı ıslahat lâyihaları isteyerek Nizâm-ı Cedîd sürecinin eşiğine gelmiştir. Saltanatı boyunca hem diplomasiye hem de düzenli ordu ve maliye reformuna öncelik vermektedir.",
    history: "Ocak 1792 itibarıyla 30 yaşında olup hükûmetteki tüm tayin ve fermanların nihai merciidir.",
    effects: [
      { label: "Meşruiyet", val: "+%10", kind: "pos" },
      { label: "Islahat İradesi", val: "Yüksek", kind: "pos" },
      { label: "Atama Yetkisi", val: "Mutlak", kind: "neu" }
    ]
  };

  const SHORT_FACTION = {
    palace: "Saray",
    bureau: "Kalemiye",
    ulema: "İlmiye",
    ayan: "Âyân",
    army: "Yeniçeri Ocağı",
    trade: "Esnaf"
  };

  const OFFICES = [
    {
      key: "sadrazam",
      role: "Sadrazam",
      fullRole: "Sadrazam (Vezîr-i A’zam)",
      duty: "Padişahın mutlak vekili; yürütmenin, mühür-ü hümâyûnun ve ordunun (Serdâr-ı Ekrem) başı.",
      man: {
        id: "koca_yusuf",
        name: "Koca Yusuf Paşa",
        factionId: "ayan",
        faction: "Âyânlar ve Taşra Eşrafı",
        current: "gelenekci",
        stanceKey: "trad",
        stanceText: "Gelenekçi",
        competence: 68,
        reform: 42,
        loyalty: 74,
        bio: "Gürcü asıllı deneyimli devlet adamı ve serdâr. İkinci sadrazamlık döneminde Avusturya ve Rusya harplerinin ardından devlet düzeninin eski kanunlara (Kanun-ı Kadîm) göre toparlanmasını savunmaktadır.",
        history: "Ocak 1792’de görevdedir. Savaş yorgunu ordu ve hazine sebebiyle sert yapısal dönüşümlere temkinli yaklaşır.",
        effects: [
          { label: "Vergi Verimi", val: "+%8", kind: "pos" },
          { label: "Disiplin", val: "+%4", kind: "pos" },
          { label: "Reform Hızı", val: "-%6", kind: "neg" }
        ],
        delta: { stability: 0, legitimacy: 0, authority: 0, faction: {} }
      },
      res: {
        id: "melek_mehmed",
        name: "Damat Melek Mehmed Paşa",
        shortNote: "Mayıs 1792’de atandı",
        factionId: "palace",
        faction: "Saray ve Hânedan",
        current: "gelenekci",
        stanceKey: "support",
        stanceText: "Ilımlı Destekçi",
        competence: 64,
        reform: 62,
        loyalty: 86,
        bio: "Kaptân-ı deryâlık ve sadaret kaymakamlığı tecrübesine sahip, sarayla akrabalık bağı bulunan kıdemli vezir. III. Selim’in ıslahat kararlarını çatışma çıkarmadan yürütmeye yatkındır.",
        history: "Tarihte Mayıs 1792’de Koca Yusuf Paşa’nın yerine sadrazamlığa tayin edilmiştir (İstanbul vekili: İznikli Ali Paşa).",
        effects: [
          { label: "Saray Uyumu", val: "+%9", kind: "pos" },
          { label: "Reform Hızı", val: "+%5", kind: "pos" },
          { label: "Âyân Rızası", val: "-%3", kind: "neg" }
        ],
        delta: { stability: 2, legitimacy: 4, authority: 2, faction: { palace: 5, ayan: -4 } }
      }
    },
    {
      key: "seyh",
      role: "Şeyhülislam",
      fullRole: "Şeyhülislam",
      duty: "İlmiye sınıfının başı; şer’i fetva verir, kadı ve müderris atamalarını yönetir.",
      man: {
        id: "mekki_mehmed",
        name: "Mekkî Mehmed Efendi",
        factionId: "ulema",
        faction: "Ulema (İlmiye)",
        current: "gelenekci",
        stanceKey: "support",
        stanceText: "Ilımlı Destekçi",
        competence: 71,
        reform: 58,
        loyalty: 76,
        bio: "Mütevazı ve uzlaşmacı tavrıyla bilinen âlim. Şer’i sınırları gözetmek kaydıyla askerî ve idari ıslahatlara fetva desteği vermeye açıktır.",
        history: "Ocak 1792’de meşihat makamındadır; ulema içindeki sert muhalefeti dengede tutmaya çalışır.",
        effects: [
          { label: "Ulema Rızası", val: "+%4", kind: "pos" },
          { label: "İstikrar", val: "+%3", kind: "pos" }
        ],
        delta: { stability: 0, legitimacy: 0, authority: 0, faction: {} }
      },
      res: {
        id: "durrizade_arif",
        name: "Dürrizâde Mehmed Arif Efendi",
        shortNote: "Temmuz 1792’de atandı",
        factionId: "ulema",
        faction: "Ulema (İlmiye)",
        current: "sentezci",
        stanceKey: "partial",
        stanceText: "Kısmi Destekçi",
        competence: 75,
        reform: 64,
        loyalty: 78,
        bio: "Köklü ilmiye ailesi Dürrizâdelerden gelen nüfuzlu hukukçu. Yüksek rütbeli devletçi ulemanın reform lâyihalarına destek vermesinde önemli rol üstlenir.",
        history: "Tarihte Temmuz 1792’de Mekkî Mehmed Efendi’nin ardından şeyhülislamlık makamına getirilmiştir.",
        effects: [
          { label: "Meşruiyet", val: "+%6", kind: "pos" },
          { label: "Vakıf Denetimi", val: "+%4", kind: "pos" },
          { label: "Sert Ulema", val: "Temkinli", kind: "neu" }
        ],
        delta: { stability: 1, legitimacy: 3, authority: 2, faction: { ulema: 4 } }
      }
    },
    {
      key: "reis",
      role: "Reîsülküttâb",
      fullRole: "Reîsülküttâb",
      duty: "Dîvân kalemlerinin şefi; antlaşmalar, yabancı elçilikler ve dış ilişkiler.",
      man: {
        id: "abdullah_birri",
        name: "Abdullah Birrî Efendi",
        factionId: "bureau",
        faction: "Bâb-ı Âli (Kalemiye)",
        current: "sentezci",
        stanceKey: "synth",
        stanceText: "Sentezci Reformcu",
        competence: 74,
        reform: 71,
        loyalty: 80,
        bio: "Bâb-ı Âli kalemlerinde yetişmiş seçkin kâtip ve diplomat. Yeniçeri Ocağı’nı bütünüyle dağıtmadan Avrupa talim ve silahlarını uyarlamayı savunan sentezci kanattandır.",
        history: "Ocak 1792’de dış ilişkilerin başındadır; Yaş Antlaşması sonrası Avrupa dengelerini yakından izler.",
        effects: [
          { label: "Diplomasi", val: "+%15", kind: "pos" },
          { label: "Reform Hızı", val: "+%6", kind: "pos" }
        ],
        delta: { stability: 0, legitimacy: 0, authority: 0, faction: {} }
      },
      res: {
        id: "mehmed_rasid",
        name: "Mehmed Râşid Efendi",
        shortNote: "Eylül 1792’de atandı",
        factionId: "bureau",
        faction: "Bâb-ı Âli (Kalemiye)",
        current: "modernist",
        stanceKey: "reform",
        stanceText: "Güçlü Reformcu",
        competence: 82,
        reform: 91,
        loyalty: 85,
        bio: "Nizâm-ı Cedîd’in en etkin sivil mimarlarından biri. Avrupa’da daimî elçiliklerin kurulması ve düzenli dış politika bürokrasisinin inşasını hararetle savunur.",
        history: "Tarihte Eylül 1792’de reîsülküttâblığa atanmış, kurumsal modernleşme lâyihalarına yön vermiştir.",
        effects: [
          { label: "Diplomasi", val: "+%20", kind: "pos" },
          { label: "Modernleşme", val: "+%10", kind: "pos" },
          { label: "Muhalif Tepkisi", val: "+%4", kind: "neg" }
        ],
        delta: { stability: -1, legitimacy: 1, authority: 4, faction: { bureau: 6, army: -3 } }
      }
    },
    {
      key: "kaptan",
      role: "Kaptân-ı Deryâ",
      fullRole: "Kaptân-ı Deryâ",
      duty: "Donanma-yı Hümâyûn, Tersâne-i Âmire ve Ege adaları idaresi.",
      man: {
        id: "giritli_huseyin",
        name: "Giritli Hüseyin Paşa",
        factionId: "palace",
        faction: "Saray ve Hânedan",
        current: "gelenekci",
        stanceKey: "support",
        stanceText: "Ilımlı Destekçi",
        competence: 79,
        reform: 60,
        loyalty: 75,
        bio: "Karadeniz ve Akdeniz seferlerinde görev almış tecrübeli deniz komutanı. Tersâne disiplininin korunması ve filo mevcudunun güçlendirilmesini önemser.",
        history: "Ocak 1792 itibarıyla Kaptân-ı Deryâ’dır.",
        effects: [
          { label: "Donanma Gücü", val: "+%12", kind: "pos" },
          { label: "Tersâne Bakımı", val: "+%5", kind: "pos" }
        ],
        delta: { stability: 0, legitimacy: 0, authority: 0, faction: {} }
      },
      res: {
        id: "kucuk_huseyin",
        name: "Küçük Hüseyin Paşa",
        shortNote: "Mart 1792’de atandı",
        factionId: "palace",
        faction: "Saray ve Hânedan",
        current: "modernist",
        stanceKey: "reform",
        stanceText: "Güçlü Reformcu",
        competence: 86,
        reform: 90,
        loyalty: 95,
        bio: "III. Selim’in en yakın sırdaş ve güvenilir paşalarından biridir. Tersâne-i Âmire’de modern mühendislik, kuru havuz ve kalyon inşasını kökten yenilemeye kararlıdır.",
        history: "Tarihte Mart 1792’de Kaptân-ı Deryâ tayin edilmiş ve donanmada geniş çaplı ıslahat başlatmıştır.",
        effects: [
          { label: "Donanma Gücü", val: "+%18", kind: "pos" },
          { label: "Gemi Teknolojisi", val: "+%12", kind: "pos" },
          { label: "Harcama", val: "+%6", kind: "neg" }
        ],
        delta: { stability: 1, legitimacy: 3, authority: 4, faction: { palace: 7 } }
      }
    },
    {
      key: "aga",
      role: "Yeniçeri Ağası",
      fullRole: "Yeniçeri Ağası",
      duty: "Yeniçeri Ocağı’nın komutanı; başkent asayişi ve muhafaza birlikleri.",
      man: {
        id: "arapzade_ahmed",
        name: "Arapzâde Ahmed Ağa",
        factionId: "army",
        faction: "Yeniçeri Ocağı",
        current: "gelenekci",
        stanceKey: "oppose",
        stanceText: "Reforma Muhalif",
        competence: 52,
        reform: 18,
        loyalty: 42,
        bio: "Ocak imtiyazlarının ve eski ulûfe düzeninin sıkı savunucusudur. Alternatif talimli ordu kurulmasını doğrudan ocağa tehdit olarak görmektedir.",
        history: "Ocak 1792’de ağalık makamındadır; başkentte yeniçeri çevrelerinin tepkisini sertleştirir.",
        effects: [
          { label: "Başkent Huzuru", val: "-%6", kind: "neg" },
          { label: "İsyan Riski", val: "+%8", kind: "neg" }
        ],
        delta: { stability: 0, legitimacy: 0, authority: 0, faction: {} }
      },
      res: {
        id: "mehmed_said_aga",
        name: "Mehmed Said Ağa",
        shortNote: "Haziran 1792’de atandı",
        factionId: "army",
        faction: "Yeniçeri Ocağı",
        current: "gelenekci",
        stanceKey: "partial",
        stanceText: "Kısmi Destekçi",
        competence: 66,
        reform: 54,
        loyalty: 70,
        bio: "Sekbanbaşı kökenli, disiplin ve başkent asayişini önceleyen komutan. Ocağın geleneksel statüsünü zedelemeden düzen sağlanabileceğine inanır.",
        history: "Tarihte Haziran 1792’de Arapzâde Ahmed Ağa’nın yerine Yeniçeri Ağası olmuştur.",
        effects: [
          { label: "Başkent Huzuru", val: "+%6", kind: "pos" },
          { label: "Kazan Riski", val: "-%9", kind: "pos" }
        ],
        delta: { stability: 5, legitimacy: 1, authority: 3, faction: { army: 5 } }
      }
    },
    {
      key: "defter",
      role: "Başdefterdar",
      fullRole: "Başdefterdar",
      duty: "Hazine-i Âmire; gelir, gider, sikke dengesi ve mali bürokrasi.",
      man: {
        id: "mehmed_serif",
        name: "Mehmed Şerif Efendi",
        factionId: "bureau",
        faction: "Bâb-ı Âli (Kalemiye)",
        current: "sentezci",
        stanceKey: "partial",
        stanceText: "Kısmi Destekçi",
        competence: 66,
        reform: 64,
        loyalty: 74,
        bio: "Ordu ve rikâb defterdarlığı tecrübesine sahip maliyeci. Savaş borçlarını dengelemek için kademeli mali kayıt ve gelir denetimi önermektedir.",
        history: "Ocak 1792’de Hazine-i Âmire’nin başındadır; sentezci ıslahat çevresiyle birlikte hareket eder.",
        effects: [
          { label: "Vergi Toplama", val: "+%9", kind: "pos" },
          { label: "Bütçe Dengesi", val: "+%4", kind: "pos" }
        ],
        delta: { stability: 0, legitimacy: 0, authority: 0, faction: {} }
      },
      res: {
        id: "haci_ibrahim",
        name: "Hacı İbrahim Efendi",
        shortNote: "Eski defterdar",
        factionId: "bureau",
        faction: "Bâb-ı Âli (Kalemiye)",
        current: "gelenekci",
        stanceKey: "trad",
        stanceText: "Gelenekçi",
        competence: 72,
        reform: 48,
        loyalty: 79,
        bio: "Daha önce de başdefterdarlık görevinde bulunmuş tecrübeli maliye bürokratı. Yeni vergi kalemleri yerine eski iltizam kayıtlarının sıkılaştırılmasını tercih eder.",
        history: "1792 öncesinde bu makamda görev yapmış deneyimli adaylardan biridir.",
        effects: [
          { label: "Esnaf Güveni", val: "+%6", kind: "pos" },
          { label: "Yolsuzluk", val: "-%3", kind: "pos" },
          { label: "Yeni Hazine", val: "Yavaş", kind: "neu" }
        ],
        delta: { stability: 2, legitimacy: 0, authority: 1, faction: { trade: 5, bureau: -2 } }
      }
    },
    {
      key: "kethuda",
      role: "Kethüda",
      fullRole: "Sadaret Kethüdası",
      duty: "Sadrazamın en yakın yardımcısı; içişleri ve Bâb-ı Âli eşgüdümü.",
      man: {
        id: "mustafa_resid",
        name: "Mustafa Reşid Efendi",
        factionId: "bureau",
        faction: "Bâb-ı Âli (Kalemiye)",
        current: "modernist",
        stanceKey: "reform",
        stanceText: "Güçlü Reformcu",
        competence: 81,
        reform: 87,
        loyalty: 88,
        bio: "Bâb-ı Âli’nin modernleşme yanlısı önde gelen bürokratlarından biri. Kalemiyede liyakat esası ve yeni idari yazışma usullerinin yerleştirilmesini savunur.",
        history: "Ocak 1792’de içişleri ve merkez eşgüdümünü yürütmektedir.",
        effects: [
          { label: "Bürokrasi", val: "+%10", kind: "pos" },
          { label: "İdari Hız", val: "+%7", kind: "pos" }
        ],
        delta: { stability: 0, legitimacy: 0, authority: 0, faction: {} }
      },
      res: {
        id: "ebubekir_ratib",
        name: "Ebûbekir Râtıb Efendi",
        shortNote: "Eylül 1792’de atandı",
        factionId: "bureau",
        faction: "Bâb-ı Âli (Kalemiye)",
        current: "modernist",
        stanceKey: "reform",
        stanceText: "Güçlü Reformcu",
        competence: 87,
        reform: 94,
        loyalty: 89,
        bio: "Viyana sefâreti gözlemlerini kapsamlı bir lâyihaya dönüştüren reformcu düşünür ve bürokrat. Avrupa askerî teşkilatının, maliyenin ve eğitimin kurumsal uyarlanmasını önerir.",
        history: "Tarihte Eylül 1792’de Sadaret Kethüdalığına getirilmiş, Nizâm-ı Cedîd tasarımına büyük katkı sunmuştur.",
        effects: [
          { label: "Bürokrasi", val: "+%14", kind: "pos" },
          { label: "Reform Hızı", val: "+%11", kind: "pos" },
          { label: "Muhalif Tepkisi", val: "+%5", kind: "neg" }
        ],
        delta: { stability: -2, legitimacy: 2, authority: 5, faction: { bureau: 7, army: -3 } }
      }
    },
    {
      key: "nisanci",
      role: "Nişancı",
      fullRole: "Nişancı (Tevkîî)",
      duty: "Fermanlara tuğra çeker. 18. yüzyılda fiilî kanun yapım yetkisi kalmamıştır.",
      man: {
        id: "nisanci_torensel",
        name: "Törensel Pâye",
        factionId: "bureau",
        faction: "Bâb-ı Âli (Kalemiye)",
        current: null,
        stanceKey: "neutral",
        stanceText: "Etkisiz",
        competence: 45,
        reform: 50,
        loyalty: 65,
        bio: "Klasik dönemdeki kanun koyucu ve tapu denetçisi ağırlığını yitirmiş, 1792 itibarıyla daha çok berat ve fermanlara tuğra çekilen protokol makamına dönüşmüştür.",
        history: "Ocak 1792’de belirgin bir siyasi ağırlığa sahip isim kayıtlı değildir.",
        effects: [
          { label: "Protokol / Meşruiyet", val: "+%3", kind: "pos" },
          { label: "Fiilî Etki", val: "Yok", kind: "neu" }
        ],
        delta: { stability: 0, legitimacy: 0, authority: 0, faction: {} }
      },
      res: null
    }
  ];

  const EXTRA_PEOPLE = [
    {
      id: "tatarcik_abdullah",
      name: "Tatarcık Abdullah Efendi",
      role: "Lâyiha Yazarı · Kazasker",
      factionId: "ulema",
      faction: "Ulema (İlmiye)",
      current: "modernist",
      stanceKey: "reform",
      stanceText: "Güçlü Reformcu",
      competence: 83,
      reform: 92,
      loyalty: 82,
      bio: "III. Selim’in isteği üzerine kaleme aldığı kapsamlı ıslahat lâyihasıyla tanınan âlim ve hukukçu. Ordu ıslahatı, mali disiplin, sikke düzeni ve taşra idaresinde köklü tedbirler önermiştir.",
      history: "1792’de sunulan lâyihaları, Nizâm-ı Cedîd kararlarının fikrî temelini oluşturan başlıca metinlerdendir.",
      effects: [
        { label: "Lâyiha Kalitesi", val: "+%14", kind: "pos" },
        { label: "Ulema İçinde Destek", val: "Sınırlı", kind: "neu" }
      ]
    }
  ];

  const FACTIONS = [
    {
      id: "palace",
      name: "Saray ve Hânedan",
      shortName: "Saray",
      icon: "./assets/ig_palace.png",
      clout: 20,
      approval: 80,
      inGov: true,
      color: "#7a5819",
      core: "Hanedan bekası, merkezi otoritenin ihyası, askerî ıslahat.",
      red: "Hanedan meşruiyeti ve atama yetkisinin sarsılması."
    },
    {
      id: "bureau",
      name: "Bâb-ı Âli (Kalemiye)",
      shortName: "Kalemiye",
      icon: "./assets/ig_bureau.png",
      clout: 20,
      approval: 68,
      inGov: true,
      color: "#275845",
      core: "İdari ve diplomatik rasyonelleşme, bürokratik üstünlük.",
      red: "Seyfiyenin (askerlerin) kalemiye üzerindeki vesayeti."
    },
    {
      id: "ulema",
      name: "Ulema (İlmiye)",
      shortName: "Ulema",
      icon: "./assets/ig_ulema.png",
      clout: 15,
      approval: 54,
      inGov: true,
      color: "#294b6e",
      core: "Şer’i otorite, vakıf dokunulmazlığı, yargı ve eğitim tekeli.",
      red: "Reformların bid’at sayılması ve vakıflara müdahale."
    },
    {
      id: "ayan",
      name: "Âyânlar ve Eşraf",
      shortName: "Âyân",
      icon: "./assets/ig_ayan.png",
      clout: 20,
      approval: 48,
      inGov: false,
      color: "#5b375b",
      core: "Malikâne ve iltizam gelirleri, bölgesel özerklik.",
      red: "Merkezin taşrada doğrudan vergi ve askerî denetim kurması."
    },
    {
      id: "army",
      name: "Yeniçeri Ocağı",
      shortName: "Yeniçeri",
      icon: "./assets/ig_army.png",
      clout: 18,
      approval: 36,
      inGov: false,
      color: "#792823",
      core: "Ulûfe ve esâme imtiyazları, askerî tekel.",
      red: "Alternatif yeni ordu kurulması ve esâme denetimi."
    },
    {
      id: "trade",
      name: "Loncalar ve Esnaf",
      shortName: "Esnaf",
      icon: "./assets/ig_trade.png",
      clout: 7,
      approval: 44,
      inGov: false,
      color: "#3f5f2d",
      core: "Gedik tekeli, narh fiyat istikrarı, düşük vergi.",
      red: "Enflasyon, sikke tağşişi ve yeni tüketim vergileri."
    }
  ];

  const LAYIHALAR = [
    {
      id: "gelenekci",
      roman: "I",
      title: "Gelenekçi Islahatçılar",
      text: "Devletin eski Kanun-ı Kadîm düzenine dönmesini, mevcut kurumların islah edilerek disiplinin sağlanmasını savunurlar.",
      peopleIds: ["koca_yusuf", "melek_mehmed", "mehmed_said_aga"]
    },
    {
      id: "sentezci",
      roman: "II",
      title: "Sentezci Reformcular",
      text: "Yeniçeri Ocağı’nı bütünüyle kaldırmadan Avrupa talim, topçuluk ve silah usullerini mevcut yapıya uyarlamayı hedeflerler.",
      peopleIds: ["abdullah_birri", "mehmed_serif", "durrizade_arif"]
    },
    {
      id: "modernist",
      roman: "III",
      title: "Kurumsal Modernistler",
      text: "Ayrı bütçeli yeni bir düzenli ordu (Nizâm-ı Cedîd), modern mühendishaneler ve profesyonel dış politika bürokrasisi önerirler.",
      peopleIds: ["tatarcik_abdullah", "mustafa_resid", "ebubekir_ratib", "mehmed_rasid", "kucuk_huseyin"]
    }
  ];

  /* =====================================================================
     State
     ===================================================================== */
  const state = {
    tab: "divan",
    swapped: {},
    history: [],
    selectedPersonId: null,
    focusFactionId: null,
    guideOpen: false,
    confirmedNotice: null,
    closed: false
  };

  function getOfficeState(office) {
    const isSwapped = !!state.swapped[office.key];
    const current = isSwapped && office.res ? office.res : office.man;
    const reserve = office.res ? (isSwapped ? office.man : office.res) : null;
    return { current, reserve, isSwapped };
  }

  function findPerson(id) {
    if (id === SULTAN.id) return { person: SULTAN, kind: "sultan", office: null, counterpart: null };
    for (const o of OFFICES) {
      const { current, reserve, isSwapped } = getOfficeState(o);
      if (current.id === id) return { person: current, kind: "active", office: o, counterpart: reserve, isSwapped };
      if (reserve && reserve.id === id) return { person: reserve, kind: "reserve", office: o, counterpart: current, isSwapped };
    }
    const extra = EXTRA_PEOPLE.find((p) => p.id === id);
    if (extra) return { person: extra, kind: "author", office: null, counterpart: null };
    return null;
  }

  function computeMetrics() {
    let stabDelta = 0, legDelta = 0, authDelta = 0;
    const factionDeltas = { palace: 0, bureau: 0, ulema: 0, ayan: 0, army: 0, trade: 0 };
    let reformSupporters = 0;

    for (const o of OFFICES) {
      const { current, isSwapped } = getOfficeState(o);
      if (current.reform >= 58) reformSupporters++;
      if (isSwapped && o.res && o.res.delta) {
        const d = o.res.delta;
        stabDelta += d.stability || 0;
        legDelta += d.legitimacy || 0;
        authDelta += d.authority || 0;
        if (d.faction) {
          for (const [fid, val] of Object.entries(d.faction)) {
            factionDeltas[fid] = (factionDeltas[fid] || 0) + val;
          }
        }
      }
    }

    const clamp = (n) => Math.max(0, Math.min(100, Math.round(n)));
    const stability = clamp(64 + stabDelta);
    const legitimacy = clamp(50 + legDelta);
    const authority = clamp(58 + authDelta);

    const factionsLive = FACTIONS.map((f) => ({
      ...f,
      liveDelta: factionDeltas[f.id] || 0,
      liveApproval: clamp(f.approval + (factionDeltas[f.id] || 0))
    }));

    const govClout = factionsLive.filter((f) => f.inGov).reduce((s, f) => s + f.clout, 0);
    const oppClout = factionsLive.filter((f) => !f.inGov).reduce((s, f) => s + f.clout, 0);
    const sadrazam = getOfficeState(OFFICES[0]).current;
    const swapCount = Object.values(state.swapped).filter(Boolean).length;

    return {
      stability, stabDelta,
      legitimacy, legDelta,
      authority, authDelta,
      reformSupporters,
      factionsLive, govClout, oppClout,
      sadrazam, swapCount
    };
  }

  function escapeHtml(s) {
    return String(s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  }

  function formatDelta(val) {
    if (!val) return "";
    return `<span class="delta-tag ${val > 0 ? "is-pos" : "is-neg"}">${val > 0 ? "+" : ""}${val}</span>`;
  }

  function riskBadge(score) {
    if (score >= 60) return { label: "Yüksek Risk", color: "var(--crimson)" };
    if (score >= 42) return { label: "Orta Risk", color: "var(--amber)" };
    return { label: "Düşük Risk", color: "var(--teal)" };
  }

  /* =====================================================================
     Render Functions
     ===================================================================== */
  function renderSummaryBar(m) {
    document.getElementById("tab-summary").innerHTML = `
      <span>İktidar desteği <strong>%${m.govClout}</strong></span>
      <span class="meta-dot" aria-hidden="true"></span>
      <span>Islahata yatkın <strong>${m.reformSupporters}/8</strong></span>
      <span class="meta-dot" aria-hidden="true"></span>
      <span>İstikrar <strong>%${m.stability}</strong></span>
    `;
  }

  function renderStatusLine(m) {
    const el = document.getElementById("status-line");
    const resetBtn = document.getElementById("btn-reset");
    const confirmLabel = document.getElementById("btn-confirm-label");

    resetBtn.disabled = m.swapCount === 0;
    confirmLabel.textContent = m.swapCount > 0 ? `Değişiklikleri Onayla (${m.swapCount})` : "Tasdik ve Devam";

    if (state.confirmedNotice) {
      const undoHtml = state.history.length > 0
        ? `<button type="button" class="status-undo" id="btn-inline-undo">Geri Al</button>`
        : "";
      el.innerHTML = `<span>${state.confirmedNotice}</span>${undoHtml}`;
      const undoBtn = document.getElementById("btn-inline-undo");
      if (undoBtn) undoBtn.addEventListener("click", undoLast);
    } else if (m.swapCount > 0) {
      el.innerHTML = `<span><strong>${m.swapCount}</strong> makam değişikliği · Sadrazam: <strong>${escapeHtml(m.sadrazam.name)}</strong></span><button type="button" class="status-undo" id="btn-inline-undo">Geri Al</button>`;
      const undoBtn = document.getElementById("btn-inline-undo");
      if (undoBtn) undoBtn.addEventListener("click", undoLast);
    } else {
      el.innerHTML = `<span>Ocak 1792 düzeni · Bekleyen atama yok.</span>`;
    }
  }

  function renderDivan(m) {
    const host = document.getElementById("view-divan");

    const rowsHtml = OFFICES.map((o) => {
      const { current, reserve, isSwapped } = getOfficeState(o);
      const st = STANCE_META[current.stanceKey];
      const activeSel = state.selectedPersonId === current.id ? " is-selected" : "";

      let reserveHtml = `<span class="reserve-none">— Aday yok —</span>`;
      if (reserve) {
        const resSel = state.selectedPersonId === reserve.id ? " is-selected" : "";
        reserveHtml = `
          <button type="button" class="reserve-btn${resSel}" data-person-id="${reserve.id}" aria-label="${escapeHtml(o.role)} adayı: ${escapeHtml(reserve.name)}">
            <span class="reserve-btn-name">${escapeHtml(reserve.name)}</span>
            <span class="reserve-btn-meta">${escapeHtml(reserve.stanceText)} · ${escapeHtml(reserve.shortNote)}</span>
          </button>
        `;
      }

      return `
        <div class="ledger-row" style="--row-accent:${st.accent}">
          <div class="office-cell">
            <span class="office-cell-name">${escapeHtml(o.role)}</span>
            <span class="office-cell-faction">${escapeHtml(SHORT_FACTION[current.factionId] || "")}</span>
          </div>

          <button type="button" class="person-btn${activeSel}" data-person-id="${current.id}" aria-label="${escapeHtml(o.role)}: ${escapeHtml(current.name)}">
            <span class="person-btn-name-row">
              <span class="person-btn-name">${escapeHtml(current.name)}</span>
              ${isSwapped ? `<span class="swapped-mark">Atandı</span>` : ""}
            </span>
            <span class="stance-dot ${st.css}">${escapeHtml(current.stanceText)}</span>
          </button>

          <div class="merit-cell">
            <span class="merit-num">${current.competence}</span>
            <div class="brass-meter"><span style="width:${current.competence}%;background:${st.accent}"></span></div>
          </div>

          <div>${reserveHtml}</div>
        </div>
      `;
    }).join("");

    host.innerHTML = `
      <div class="divan-split">
        <!-- LEFT WING: Commanding Large III. Selim Portrait + Sovereign Status (ALWAYS Padişah!) -->
        <aside class="sovereign-wing">
          <div class="sovereign-top">
            <button type="button" class="oil-portrait-btn" data-person-id="sultan" aria-label="Padişah III. Selim tezkiresini aç">
              <span class="oil-portrait-inner">
                <img src="./assets/selim_iii.png" alt="Sultan III. Selim Han portresi">
              </span>
            </button>
            <div class="sovereign-eyebrow">Padişah</div>
            <button type="button" class="sovereign-name-btn" data-person-id="sultan">III. Selim</button>
            <div class="stance-dot st-teal">Islahatı destekliyor</div>
            <div class="sovereign-meta">Cülûs: 1789 · Osmânoğulları</div>
            <button type="button" class="sovereign-cta" data-person-id="sultan">Tezkire-i Ahvâl</button>
          </div>

          <div>
            <div class="sovereign-gauges">
              <div class="gauge-row">
                <div class="gauge-head">
                  <span>İstikrar</span>
                  <span>${formatDelta(m.stabDelta)}<strong>%${m.stability}</strong></span>
                </div>
                <div class="brass-meter"><span style="width:${m.stability}%;background:var(--teal)"></span></div>
              </div>
              <div class="gauge-row">
                <div class="gauge-head">
                  <span>Hükümdarın Meşruiyeti</span>
                  <span>${formatDelta(m.legDelta)}<strong>%${m.legitimacy}</strong></span>
                </div>
                <div class="brass-meter"><span style="width:${m.legitimacy}%;background:var(--gold)"></span></div>
              </div>
              <div class="gauge-row">
                <div class="gauge-head">
                  <span>Devlet Otoritesi</span>
                  <span>${formatDelta(m.authDelta)}<strong>%${m.authority}</strong></span>
                </div>
                <div class="brass-meter"><span style="width:${m.authority}%;background:var(--crimson)"></span></div>
              </div>
            </div>
            <div class="sovereign-foot">
              <span>Islahata Yatkın Makam</span>
              <strong>${m.reformSupporters} / 8</strong>
            </div>
          </div>
        </aside>

        <!-- RIGHT WING: Wide Editorial Imperial Roster (ZERO portraits for other officials!) -->
        <section class="sheet ledger-wing">
          <div class="sheet-head">
            <h2 class="sheet-title">Dîvân ve Bâb-ı Âli</h2>
            <span class="sheet-note">Tezkire ve atama için herhangi bir devlet adamının adına tıklayın</span>
          </div>
          <div class="ledger-cols-head" aria-hidden="true">
            <span>Makam</span>
            <span>Görevdeki Devlet Adamı</span>
            <span>Liyakat</span>
            <span>Yedek Aday</span>
          </div>
          <div class="ledger-rows">
            ${rowsHtml}
          </div>
        </section>
      </div>
    `;
  }

  function renderOzet(m) {
    const host = document.getElementById("view-ozet");
    const ulema = m.factionsLive.find((f) => f.id === "ulema");
    const army = m.factionsLive.find((f) => f.id === "army");
    const ayan = m.factionsLive.find((f) => f.id === "ayan");
    const halRisk = riskBadge(100 - ulema.liveApproval);
    const kazanRisk = riskBadge(100 - army.liveApproval);
    const ayanRisk = riskBadge(100 - ayan.liveApproval);

    host.innerHTML = `
      <div class="ozet-split">
        <aside class="sovereign-wing" style="justify-content:center;gap:14px">
          <div class="sovereign-top">
            <button type="button" class="oil-portrait-btn" data-person-id="sultan" aria-label="III. Selim tezkiresi">
              <span class="oil-portrait-inner">
                <img src="./assets/selim_iii.png" alt="Sultan III. Selim Han portresi">
              </span>
            </button>
            <div class="sovereign-eyebrow">Padişah</div>
            <button type="button" class="sovereign-name-btn" data-person-id="sultan">III. Selim</button>
            <div class="sovereign-meta">Devlet-i Aliyye-i Osmâniyye</div>
            <button type="button" class="sovereign-cta" data-person-id="sultan">Tezkire-i Ahvâl</button>
          </div>
        </aside>

        <div class="ozet-right">
          <section class="sheet">
            <div class="sheet-head">
              <h2 class="sheet-title">Devlet Künyesi</h2>
              <span class="sheet-note">10 Ocak 1792 · Yaş Antlaşması sonrası</span>
            </div>
            <div class="kv-table">
              <div class="kv-item"><span class="kv-label">Hükümdar</span><span class="kv-val">III. Selim</span></div>
              <div class="kv-item"><span class="kv-label">Nüfus</span><span class="kv-val">26.000.000</span></div>
              <div class="kv-item"><span class="kv-label">Sadrazam</span><span class="kv-val">${escapeHtml(m.sadrazam.name)}</span></div>
              <div class="kv-item"><span class="kv-label">İstikrar</span><span class="kv-val">${formatDelta(m.stabDelta)}%${m.stability}</span></div>
              <div class="kv-item"><span class="kv-label">Yönetim Biçimi</span><span class="kv-val">Mutlak Monarşi</span></div>
              <div class="kv-item"><span class="kv-label">Meşruiyet</span><span class="kv-val">${formatDelta(m.legDelta)}%${m.legitimacy}</span></div>
              <div class="kv-item"><span class="kv-label">Vergi Oranı</span><span class="kv-val">%22</span></div>
              <div class="kv-item"><span class="kv-label">Devlet Otoritesi</span><span class="kv-val">${formatDelta(m.authDelta)}%${m.authority}</span></div>
            </div>
          </section>

          <section class="sheet">
            <div class="sheet-head">
              <h2 class="sheet-title">Bir Karar Nasıl Çıkar</h2>
              <span class="sheet-note">Bâb-ı Âli usulü</span>
            </div>
            <div class="flow-grid">
              <div class="flow-step">
                <span class="flow-roman">I</span>
                <span class="flow-title">Telhis / Takrir</span>
                <span class="flow-desc">Bâb-ı Âli arz eder</span>
              </div>
              <span class="flow-sep" aria-hidden="true">→</span>
              <div class="flow-step">
                <span class="flow-roman">II</span>
                <span class="flow-title">Hatt-ı Hümâyûn</span>
                <span class="flow-desc">Padişah karar verir</span>
              </div>
              <span class="flow-sep" aria-hidden="true">→</span>
              <div class="flow-step">
                <span class="flow-roman">III</span>
                <span class="flow-title">Ferman / Berât</span>
                <span class="flow-desc">Dîvân kalemleri yazar</span>
              </div>
            </div>
          </section>

          <section class="sheet">
            <div class="sheet-head">
              <h2 class="sheet-title">Tahtı Sarsabilecek Tehlikeler</h2>
              <span class="sheet-note">Anlık zümre dengesine göre</span>
            </div>
            <div class="crisis-row-grid">
              <div class="crisis-item">
                <span class="crisis-title">Hal’ Fetvası</span>
                <span class="crisis-desc">İlmiye memnuniyeti çökerse taht sorgulanır.</span>
                <span class="crisis-status" style="color:${halRisk.color}">${halRisk.label} · Ulema %${ulema.liveApproval}</span>
              </div>
              <div class="crisis-item">
                <span class="crisis-title">Kazan Kaldırma</span>
                <span class="crisis-desc">Yeniçeri Ocağı ayrıcalıkları için ayaklanır.</span>
                <span class="crisis-status" style="color:${kazanRisk.color}">${kazanRisk.label} · Ocak %${army.liveApproval}</span>
              </div>
              <div class="crisis-item">
                <span class="crisis-title">Âyân İtaatsizliği</span>
                <span class="crisis-desc">Taşrada vergi ve asker sevki reddedilir.</span>
                <span class="crisis-status" style="color:${ayanRisk.color}">${ayanRisk.label} · Âyân %${ayan.liveApproval}</span>
              </div>
            </div>
          </section>
        </div>
      </div>
    `;
  }

  function renderZumre(m) {
    const host = document.getElementById("view-zumre");
    const gov = m.factionsLive.filter((f) => f.inGov);
    const opp = m.factionsLive.filter((f) => !f.inGov);
    const ordered = [...gov, ...opp];

    const barHtml = ordered.map((f, idx) => {
      const govEdge = idx === gov.length ? " is-gov-edge" : "";
      const focused = state.focusFactionId === f.id ? " is-focus" : "";
      return `<button type="button" class="power-seg${govEdge}${focused}" data-faction-id="${f.id}" style="width:${f.clout}%;background:${f.color}" title="${escapeHtml(f.name)} — %${f.clout}">${escapeHtml(f.shortName)} ${f.clout}</button>`;
    }).join("");

    const rowHtml = (f) => {
      const barColor = f.liveApproval >= 60 ? "var(--teal)" : f.liveApproval >= 45 ? "var(--gold)" : "var(--crimson)";
      const focused = state.focusFactionId === f.id ? " is-focus" : "";
      return `
        <div class="faction-row${focused}">
          <img class="faction-medallion" src="${f.icon}" alt="">
          <div class="faction-body">
            <div class="faction-top">
              <span class="faction-name">${escapeHtml(f.name)}</span>
              <span class="faction-clout">%${f.clout} Nüfuz</span>
            </div>
            <div class="faction-core">${escapeHtml(f.core)}</div>
            <div class="faction-red">Kırmızı çizgi: ${escapeHtml(f.red)}</div>
            <div class="faction-meter">
              <span>Memnuniyet ${formatDelta(f.liveDelta)}<strong>%${f.liveApproval}</strong></span>
              <div class="brass-meter"><span style="width:${f.liveApproval}%;background:${barColor}"></span></div>
            </div>
          </div>
        </div>
      `;
    };

    host.innerHTML = `
      <div class="zumre-wrap">
        <div class="power-bar" role="group" aria-label="Zümre nüfuz dağılımı">${barHtml}</div>
        <div class="zumre-cols">
          <section class="sheet">
            <div class="sheet-head">
              <h2 class="sheet-title">İktidarda (%${m.govClout})</h2>
              <span class="sheet-note">Hükümet koalisyonu</span>
            </div>
            <div class="faction-list">${gov.map(rowHtml).join("")}</div>
          </section>
          <section class="sheet">
            <div class="sheet-head">
              <h2 class="sheet-title">İktidar Dışında (%${m.oppClout})</h2>
              <span class="sheet-note">Denge ve muhalefet blokları</span>
            </div>
            <div class="faction-list">${opp.map(rowHtml).join("")}</div>
          </section>
        </div>
      </div>
    `;
  }

  function renderLayiha() {
    const host = document.getElementById("view-layiha");
    const activeCurrents = OFFICES.map((o) => getOfficeState(o).current.current);

    const colsHtml = LAYIHALAR.map((l) => {
      const activeCount = activeCurrents.filter((c) => c === l.id).length;
      const peopleHtml = l.peopleIds.map((pid) => {
        const found = findPerson(pid);
        if (!found) return "";
        const { person, kind, office } = found;
        const roleText = kind === "active"
          ? `${office.role} · Görevde`
          : kind === "reserve"
            ? `${office.role} Adayı`
            : person.role;
        return `
          <button type="button" class="layiha-person-row" data-person-id="${person.id}">
            <div>
              <div class="layiha-person-name">${escapeHtml(person.name)}</div>
              <div class="layiha-person-role">${escapeHtml(roleText)}</div>
            </div>
            <span class="layiha-open-hint">Tezkire</span>
          </button>
        `;
      }).join("");

      return `
        <article class="layiha-col">
          <span class="layiha-roman">${l.roman}</span>
          <h2 class="layiha-title">${escapeHtml(l.title)}</h2>
          <div class="layiha-count">Dîvân’da ${activeCount} aktif temsilci</div>
          <p class="layiha-desc">${escapeHtml(l.text)}</p>
          <div class="layiha-subhead">Öne Çıkan İsimler</div>
          <div class="layiha-list">${peopleHtml}</div>
        </article>
      `;
    }).join("");

    host.innerHTML = `<section class="sheet layiha-sheet">${colsHtml}</section>`;
  }

  function renderDrawer() {
    const drawer = document.getElementById("detail-drawer");
    const backdrop = document.getElementById("drawer-backdrop");

    if (!state.selectedPersonId) {
      drawer.classList.remove("is-open");
      backdrop.classList.remove("is-open");
      setTimeout(() => {
        if (!state.selectedPersonId) {
          drawer.hidden = true;
          backdrop.hidden = true;
        }
      }, 220);
      return;
    }

    const found = findPerson(state.selectedPersonId);
    if (!found) return;
    const { person, kind, office, counterpart } = found;

    const statusText = kind === "sultan" ? "Hükümdar"
      : kind === "active" ? "Görevde"
      : kind === "reserve" ? "Yedek Aday"
      : "Lâyiha Yazarı";

    const officeTitle = kind === "sultan" ? "Devlet-i Aliyye Padişahı"
      : office ? office.fullRole
      : person.role;

    const stCss = kind === "sultan" ? "st-teal" : STANCE_META[person.stanceKey].css;

    // ONLY III. Selim has a portrait in the details drawer (large gilded oil frame!)
    const portraitHtml = kind === "sultan"
      ? `<div class="drawer-oil-frame"><img src="./assets/selim_iii.png" alt="Sultan III. Selim Han"></div>`
      : "";

    const effectsHtml = (person.effects || []).map((e) => {
      const cls = e.kind === "pos" ? "eff-pos" : e.kind === "neg" ? "eff-neg" : "eff-neu";
      return `<span class="${cls}">${escapeHtml(e.label)} ${escapeHtml(e.val)}</span>`;
    }).join("");

    let compareHtml = "";
    if (kind === "reserve" && counterpart) {
      const compDiff = person.competence - counterpart.competence;
      const refDiff = person.reform - counterpart.reform;
      const loyDiff = person.loyalty - counterpart.loyalty;
      const diffSpan = (d) => `<span class="compare-diff" style="color:${d > 0 ? "var(--teal)" : d < 0 ? "var(--crimson)" : "var(--slate)"}">${d > 0 ? "+" : ""}${d}</span>`;
      compareHtml = `
        <div class="drawer-section">
          <div class="drawer-sec-title">Mevcut Görevli ile Karşılaştırma</div>
          <div class="compare-ledger">
            <div class="compare-head">Mevcut: <strong>${escapeHtml(counterpart.name)}</strong> → Aday: <strong>${escapeHtml(person.name)}</strong></div>
            <div class="compare-row"><span>Liyakat</span><span>${counterpart.competence} → ${person.competence}</span>${diffSpan(compDiff)}</div>
            <div class="compare-row"><span>Reform Eğilimi</span><span>${counterpart.reform} → ${person.reform}</span>${diffSpan(refDiff)}</div>
            <div class="compare-row"><span>Saraya Bağlılık</span><span>${counterpart.loyalty} → ${person.loyalty}</span>${diffSpan(loyDiff)}</div>
          </div>
        </div>
      `;
    }

    let footerHtml = `<button type="button" class="btn-secondary" id="drawer-btn-close">Kapat</button>`;
    if (kind === "reserve" && office) {
      footerHtml = `
        <button type="button" class="btn-secondary" data-open-id="${counterpart.id}">Mevcut Görevli</button>
        <button type="button" class="btn-primary" id="drawer-btn-appoint" data-office-key="${office.key}">Hatt-ı Hümâyûn ile Ata</button>
      `;
    } else if (kind === "active" && counterpart) {
      footerHtml = `
        <button type="button" class="btn-secondary" id="drawer-btn-close">Kapat</button>
        <button type="button" class="btn-primary" data-open-id="${counterpart.id}">Yedek Adayı İncele</button>
      `;
    }

    drawer.innerHTML = `
      <div class="drawer-topbar">
        <span class="drawer-eyebrow">Tezkire-i Ahvâl</span>
        <button type="button" class="drawer-close-btn" id="drawer-x" aria-label="Detayları kapat">×</button>
      </div>
      <div class="drawer-body">
        <div class="drawer-header">
          ${portraitHtml}
          <div class="drawer-id">
            <span class="drawer-status">${statusText}</span>
            <h2 class="drawer-name" id="drawer-name">${escapeHtml(person.name)}</h2>
            <div class="drawer-office">${escapeHtml(officeTitle)}</div>
            <div class="stance-dot ${stCss}" style="margin-top:4px">${escapeHtml(person.stanceText)}</div>
          </div>
        </div>

        <div class="drawer-section">
          <div class="drawer-sec-title">Kısa Hal Tercümesi</div>
          <p class="drawer-prose">${escapeHtml(person.bio)}</p>
        </div>

        <div class="drawer-section">
          <div class="drawer-sec-title">Künye ve Makam</div>
          <div class="drawer-meta-grid">
            <div>
              <div class="drawer-meta-label">Mensup Olduğu Zümre</div>
              <div class="drawer-meta-val">${escapeHtml(person.faction)}</div>
            </div>
            <div>
              <div class="drawer-meta-label">${kind === "sultan" ? "Cülûs Yılı" : "Siyasî Eğilim"}</div>
              <div class="drawer-meta-val">${escapeHtml(kind === "sultan" ? person.reignStart : person.stanceText)}</div>
            </div>
          </div>
          ${office ? `<p class="drawer-prose" style="font-size:17px;color:var(--ink-muted);margin-top:4px"><em>Makam Yetkisi:</em> ${escapeHtml(office.duty)}</p>` : ""}
        </div>

        <div class="drawer-section">
          <div class="drawer-sec-title">Nitelikler</div>
          <div class="drawer-stats">
            <div class="gauge-row">
              <div class="gauge-head"><span>Liyakat ve İdare</span><strong>${person.competence}</strong></div>
              <div class="brass-meter"><span style="width:${person.competence}%;background:var(--gold)"></span></div>
            </div>
            <div class="gauge-row">
              <div class="gauge-head"><span>Reform Eğilimi</span><strong>${person.reform}</strong></div>
              <div class="brass-meter"><span style="width:${person.reform}%;background:var(--teal)"></span></div>
            </div>
            <div class="gauge-row">
              <div class="gauge-head"><span>Saraya Bağlılık</span><strong>${person.loyalty}</strong></div>
              <div class="brass-meter"><span style="width:${person.loyalty}%;background:var(--crimson)"></span></div>
            </div>
          </div>
        </div>

        <div class="drawer-section">
          <div class="drawer-sec-title">Devlet Üzerindeki Etkileri</div>
          <div class="effect-row">${effectsHtml}</div>
        </div>

        ${compareHtml}

        <div class="drawer-history">${escapeHtml(person.history)}</div>
      </div>
      <div class="drawer-footer">${footerHtml}</div>
    `;

    backdrop.hidden = false;
    drawer.hidden = false;
    requestAnimationFrame(() => {
      backdrop.classList.add("is-open");
      drawer.classList.add("is-open");
    });

    document.getElementById("drawer-x").addEventListener("click", closeDrawer);
    const closeBtn = document.getElementById("drawer-btn-close");
    if (closeBtn) closeBtn.addEventListener("click", closeDrawer);
    const openOther = drawer.querySelector("[data-open-id]");
    if (openOther) openOther.addEventListener("click", () => openPerson(openOther.dataset.openId));
    const appointBtn = document.getElementById("drawer-btn-appoint");
    if (appointBtn) appointBtn.addEventListener("click", () => appointOffice(appointBtn.dataset.officeKey));
  }

  function renderAll() {
    const m = computeMetrics();
    renderSummaryBar(m);
    renderStatusLine(m);
    renderDivan(m);
    renderOzet(m);
    renderZumre(m);
    renderLayiha();

    document.querySelectorAll(".nav-tab").forEach((btn) => {
      const on = btn.dataset.tab === state.tab;
      btn.classList.toggle("is-active", on);
      btn.setAttribute("aria-selected", on ? "true" : "false");
    });
    document.querySelectorAll(".view").forEach((sec) => {
      const on = sec.id === "view-" + state.tab;
      sec.classList.toggle("is-active", on);
      sec.hidden = !on;
    });
  }

  /* =====================================================================
     Actions & Wiring
     ===================================================================== */
  function openPerson(id) {
    state.selectedPersonId = id;
    renderAll();
    renderDrawer();
  }

  function closeDrawer() {
    state.selectedPersonId = null;
    renderAll();
    renderDrawer();
  }

  function appointOffice(officeKey) {
    const office = OFFICES.find((o) => o.key === officeKey);
    if (!office || !office.res) return;
    const prev = !!state.swapped[officeKey];
    state.swapped[officeKey] = !prev;
    const { current } = getOfficeState(office);
    state.history.push({ key: officeKey, prev, name: current.name });
    state.selectedPersonId = current.id;
    state.confirmedNotice = `<strong>${escapeHtml(current.name)}</strong>, ${escapeHtml(office.role)} makamına atandı.`;
    renderAll();
    renderDrawer();
  }

  function undoLast() {
    const last = state.history.pop();
    if (!last) return;
    state.swapped[last.key] = last.prev;
    const office = OFFICES.find((o) => o.key === last.key);
    const { current } = getOfficeState(office);
    state.confirmedNotice = `Son atama geri alındı; ${escapeHtml(office.role)} makamında yeniden <strong>${escapeHtml(current.name)}</strong> bulunmaktadır.`;
    if (state.selectedPersonId) state.selectedPersonId = current.id;
    renderAll();
    if (state.selectedPersonId) renderDrawer();
  }

  function resetAllSwaps() {
    state.swapped = {};
    state.history = [];
    state.confirmedNotice = "Tüm makamlar 10 Ocak 1792 başlangıç düzenine döndürüldü.";
    renderAll();
    if (state.selectedPersonId) renderDrawer();
  }

  function setTab(tabId) {
    state.tab = tabId;
    state.confirmedNotice = null;
    renderAll();
  }

  function toggleGuide(force) {
    state.guideOpen = typeof force === "boolean" ? force : !state.guideOpen;
    document.getElementById("guide-popover").hidden = !state.guideOpen;
    document.getElementById("btn-guide").setAttribute("aria-expanded", String(state.guideOpen));
  }

  function toggleFullscreen() {
    if (!document.fullscreenElement) {
      document.documentElement.requestFullscreen?.().catch(() => {});
    } else {
      document.exitFullscreen?.().catch(() => {});
    }
  }

  document.getElementById("workspace").addEventListener("click", (e) => {
    const personBtn = e.target.closest("[data-person-id]");
    if (personBtn) { openPerson(personBtn.dataset.personId); return; }
    const factionBtn = e.target.closest("[data-faction-id]");
    if (factionBtn) {
      const fid = factionBtn.dataset.factionId;
      state.focusFactionId = state.focusFactionId === fid ? null : fid;
      renderZumre(computeMetrics());
    }
  });

  document.querySelectorAll(".nav-tab").forEach((btn) => btn.addEventListener("click", () => setTab(btn.dataset.tab)));
  document.getElementById("btn-guide").addEventListener("click", () => toggleGuide());
  document.getElementById("btn-guide-close").addEventListener("click", () => toggleGuide(false));
  document.getElementById("btn-fullscreen").addEventListener("click", toggleFullscreen);
  document.addEventListener("fullscreenchange", () => {
    document.getElementById("fs-label").textContent = document.fullscreenElement ? "Tam Ekrandan Çık" : "Tam Ekran";
  });

  document.getElementById("btn-reset").addEventListener("click", resetAllSwaps);
  document.getElementById("btn-confirm").addEventListener("click", () => {
    const m = computeMetrics();
    state.confirmedNotice = m.swapCount > 0
      ? `Hatt-ı hümâyûn tasdik olundu · <strong>${m.swapCount}</strong> değişiklik yürürlüğe girdi.`
      : "Dîvân düzeni tasdik olundu · 10 Ocak 1792.";
    state.history = [];
    renderAll();
  });

  document.getElementById("btn-close-gov").addEventListener("click", () => {
    toggleGuide(false);
    closeDrawer();
    document.getElementById("closed-overlay").hidden = false;
  });
  document.getElementById("btn-reopen").addEventListener("click", () => {
    document.getElementById("closed-overlay").hidden = true;
  });
  document.getElementById("drawer-backdrop").addEventListener("click", closeDrawer);

  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape") {
      if (state.selectedPersonId) { closeDrawer(); return; }
      if (state.guideOpen) { toggleGuide(false); return; }
    }
    if (e.target.matches("input, textarea")) return;
    if (e.key === "1") setTab("ozet");
    if (e.key === "2") setTab("divan");
    if (e.key === "3") setTab("zumre");
    if (e.key === "4") setTab("layiha");
    if (e.key === "f" || e.key === "F") toggleFullscreen();
  });

  const rawHash = (location.hash || "").replace(/^#/, "").trim();
  if (rawHash) {
    const [hTab, hPerson] = rawHash.split("/");
    if (["ozet", "divan", "zumre", "layiha"].includes(hTab)) state.tab = hTab;
    if (hPerson && findPerson(hPerson)) state.selectedPersonId = hPerson;
  }

  renderAll();
  if (state.selectedPersonId) renderDrawer();
})();

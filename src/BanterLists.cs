using System;
using System.Collections.Generic;

namespace ExpandedRetinue
{
    internal static partial class Banters
    {
        // List IDs from World/Dialogs/BantersList/Areas (including DLC), game 1.7.2.2549.
        // Resolve membership from the running game so blueprint edits are respected.
        static readonly HashSet<string> LocalLists=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "1749b0c18e2e404fa173c1267c5adf97", // AchilleasKidnapping_Banterlist
            "6fce0446c9ba4e548b57f1aa0da971e5", // AncientTrap_Entrance_Banterlist
            "cc78037f0e9e4db98df7f642e3238ff2", // ArcheotechReactor_Entrance_BanterList
            "f9a51cfeaddb4dcc858126c02ecbfa9e", // BottomlessPit_Banter_BanterList
            "afb886617dba4ebd901ead7b3cd07832", // CommandCenter_Entrance_BanterList
            "b55b6f97247148bca4776dfe35cad422", // DHGS_Entrance_BanterList
            "f3ee7cf9c769410984d9a93b1793fe3b", // ChapellaHaunted_BanterList
            "cac565f9db6a4ee69185ef1ef6dfb531", // Chapella_BanterList
            "2be3744781f34545982af88a63d5a181", // CryptArena_BanterList
            "54e4a8a436b3407e9b50e2b1e2ca9ce6", // CryptDark_BanterList
            "86540a30c1704c479e3a9d86bd17372f", // CryptDark_Tomb_BanterList
            "45f96d7656044b70addc64017299611c", // DT_BanterList
            "02737187321c4a0fb223057b60577811", // EngineRoom_BanterList
            "aff2c3c1349a49d58579d77e7b59b996", // LTAccid_BanterList
            "7de60d2a1a5444a0967561e5c174d224", // LTDef_BanterList
            "204338f6878f43e1a87baa6070f7ad2b", // OfDeck_BanterList
            "82aabb8810124f3295245371c474e99f", // Reliquary_BanterList
            "cffa0293ac3c43abbf474c9cf1b9096f", // BoardingShip_Banterlist
            "56bdc62fd8c9446c8f0e4458413fc914", // FeudalWorld_Banterlist
            "19a350f30be742638f80cfff5ee7fbf4", // RaycadMinoris_Banterlist
            "0926b859003548b6b33bffe3f16e5ae7", // TreasureWorld_Banterlist
            "c0c872ffc62f4a64b1ebe2bc42821491", // TreasureWorld_Enter_Banterlist
            "3d94061511184a349d0e8433932829fd", // TreasureWorld_Exploring_Banterlist
            "91f05edc0f89422e85771017e9116618", // TreasureWorld_Loot_Banterlist
            "865dc71b76a94048944f67725c7276f3", // VigilPalace_Banterlist
            "f8b94bc9bd3b4b76979f050137370e69", // BeastArena_BeforeTeamsterBattleBanterList
            "7a98d01a85a34da0a6e6cc86261a542a", // FT_Enterance_BanterList
            "f035b004a6bb4355a1d00c0d03cbd972", // FlayerTemple_BanterList
            "a26493a5c5554defaece146071ca5750", // Medicare_FirstVisit_BanterList
            "9004fa2d51ea47c780ce8e2f8b48c73c", // Medicare_SerfNoBanterList
            "e7521292380f4478942927a9a3b81103", // Medicare_SerfYesBanterList
            "90a6cdb2b81146b9837621ac43f1aea4", // Medicare_Upgrade_BanterList
            "7805d8b01f254892a7fb73066d2c8483", // Museion_ExhibitViewBanterList
            "c32ccdbfcbe94107909d334a3fc3a745", // Museion_ExhibitionDargonusBanterList
            "9fe533b501864b79874369fe2a542d40", // Museion_Exhibition_ChronomancerBanterList
            "629a84401f0f42f8b9cd8f18668d39ee", // Museion_HardlightLab_EntranceBanterList
            "5c6c4a45592b420aa4a9184c74aefd14", // Museion_KriegBanterList
            "d86ed46241c9410cb1584bb11417b1ca", // Museion_NecronPuzzleBanterList
            "1d0aef089aa24f48b2c229dfbf45cd16", // Museion_RogueTradersBanterList
            "7e147aa14b914a3da14ca7186008f238", // Oilplatform_LandingBanterList
            "c3f8e273f07349b8a4e625848c57b99c", // SurvivalCamp_AfterOathBarkBanterList
            "6399dab1200342bb9806c62dbf72b24c", // Survival_Camp_AfterTrapBanterList
            "7d22f590018c48cdb8771cf2ea874d94", // Survival_Camp_BeforeCampBattleBanterList
            "3c1ec5ec734f41b0b64c361ee71dfcfa", // Survival_Camp_BeforeRegicideBanterList
            "2905f1b173e240b0a2e37da53580b935", // Survival_Camp_EnterBanterList
            "ae0400171cfa484f8e7a5cf6c394cc83", // Survival_Camp_GunShop_BanterList
            "05d271d7e18a4a1e934384c3062e9efc", // AE_AfterMerasurgeon_Banterlist
            "34e024c9e85e42c695abc94b44fc3618", // AE_Banterlist
            "6fdee34a08264a0db3771b6fedc1fe79", // AZ_Banterlist
            "f022b24d2f1c4e3cbe2b53f71e80fbc6", // BAT_Banterlist
            "74d55813bbb942dbab7dfe0fd8bb662a", // BA_AfterRitual_Banterlist
            "bbf505802957421cb046bd9648b05f6c", // BA_LuciusEscaped_Banterlist
            "64d2243ef8484441a51d76c3f186e707", // BA_Upperdecks_1_Banterlist
            "acbffcc91c6b442c989a4b1099f76680", // BA_Upperdecks_2_Banterlist
            "10aed171039740399f69c9c0d0d20802", // BA_Upperdecks_3_Banterlist
            "4c575187fd4341738f1d188966edda08", // CH_Banterlist
            "82fedfa3a86243e09e65685be012e6f0", // CH_BeforePrison_Banterlist
            "ce1bb5b092694f2e832992a1316c0afd", // CH_Chambers_2_banterlist
            "c30a2335d5104efc99958353126250a2", // CR_Banterlist
            "e86a447cc11942e99f4ac4a02f947476", // GW_Banterlist
            "55211447222847ba92afff8a114ed004", // GW_FirstPuzzleEnd_Banterlist
            "df0243589f0646febb6fe7456e4bd19f", // GW_SecondPuzzleEnd_Banterlist
            "976afd49d2374ddd989f58766905f860", // GW_SecondPuzzleStart_Banterlist
            "2723231e19424fbabfa3f152ee474d54", // GW_ThirdPuzzleEnd_Banterlist
            "4cc18ceeb33b4928b7a2a9ce2bbc2921", // GW_ThirdPuzzleStart_Banterlist
            "4835eec4be5e4833b00570c0a96c1f83", // GW_banterlist_puzzle
            "298b34c5d3414da4b4bdfaf1e4b70d9c", // PR_Banterlist
            "9b7850af845847a5bf07194e2f71a52f", // DargonusSiegePalace_Entrance_BanterList
            "21d15f0305d54490a2fc4ce436bca1e7", // DargonusSiege_Entrance_BanterList
            "515fb847dd45485b92615913f3d6e223", // Dargonus_Entrance_BanterList
            "110f651041ea44de8e155896494b5591", // DeadlyGardens_Entrance_BanterList
            "6fc82ba4e8b44bc5b9c8a22c59a43e5b", // Epithaphia_DeadNecrons_Banterlist
            "e2b2b4c17d8b4fa5a74cfbb1d66c5295", // FFAmasekus_Entrance_Banterlist
            "b617abcc25cf4189b707e3c033567c74", // FFAtrium_Entrance_Banterlist
            "43e868ef34b9466dbb79c714e0506658", // FFDocks_Entrance_Banterlist
            "c0ae35caf772490ca30c0b9b8256a7cc", // FFPalace_Entrance_Banterlist
            "cbc1aaa559dc45b18197e1724a428a78", // FFSlums_Entrance_Banterlist
            "22fb03790f9e4426a746560b44249d57", // FWSH_Entrance_Banterlist
            "8b5dc2556a6542c7825ac0227f2ec2e1", // ForgeWorld_Entrance_Banterlist
            "e0434cc627f34b3d8ceaa1ebeb7c1422", // HeinrixQuest1_Entrance_Banterlist
            "8a8650f0d97348c5a835fecc455874e0", // JaeCargo_Entrance_Banterlist
            "d638043f25504d1bac2fe89397409e14", // JailPlanetoid_Entrance_BanterList
            "38f34c8c0dad4e5d99a3a54cc38b2e05", // JanusJungle_Entrance_BanterList
            "efc247d1a7ef474c86fedf5297846aef", // JanusPalace_Entrance_BanterList
            "6a018fad52b34fedb862d699643bd47d", // JanusTown_Banter_BanterList
            "3fd3fdeea0e14bdba579ad79e6880f4f", // KhraveRuins_Entrance_Banterlist
            "cd0731363b00422eb5fbdd0079e12a65", // LowerDecks_Entrance_Banterlist
            "2218a6d47d964a8e890cdd27d04ba0b6", // Macrocannon_Entrance_Banterlist
            "df94b1932d084de88f4b140ec7274dec", // NavisNobilite_Entrance_BanterList
            "ec5122c474004dcab84662e729900ff4", // NecronObelisk_AfterFight_Banterlist
            "73eff6bd02d14cadb3ccd85ec8781e28", // NecronObelisk_Entrance_Banterlist
            "b598077a7348460d8d14d3620a6216b5", // PenalWorld_Entrance_Banterlist
            "67b1bc9162764c6eac1ac25b60fb7028", // QuarryWorld_Altar_Banterlist
            "0151605ef90c405f979113f7d8856f14", // QuarryWorld_Entrance_Banterlist
            "586a930899f144ffaa83f41237610d5c", // SpaceScavengers_Entrance_Banterlist
            "36cc506a5445426e9f84dcaf85d541d9", // StarportAfter_Entrance_BanterList
            "a192897af3b04a5cbfa46c82c0bdaa6f", // Starport_Entrance_BanterList
            "1f1d794cde444572a57140d6d9262a52", // StolenSun_Banter_BanterList
            "02b2f27b8f9841aa9786430471d71cb8", // TaintedStreetsAfter_Banter_BanterList
            "a1a7ecb56bf5489783261045eec86792", // TaintedStreets_Banter_BanterList
            "82a01a423b4442f39707c3d031485748", // TaintedStreets_Glass_BanterList
            "a762efbb12e842fe930e505e3e8acfb4", // TechArcGrave_Bodies_BanterList
            "c50134afac114e08a6cccbff0723e9d6", // TheLure_Entrance_Banterlist
            "d80eb4b8154b4eae8eae00c9cbbc45fc", // WarWorldBunker_Entrance_BanterList
            "63bfb6aac54d4361a0672d21df53db04", // YrlietKidnapping_Banterlist
        };
    }
}

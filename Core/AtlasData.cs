namespace GoldFever.Core;

/// <summary>Sprite regions (name:sheet:x0,y0,x1,y1) matching tools/regions.txt.</summary>
public static class AtlasData
{
    public const string Regions = """
# name:sheet:x0,y0,x1,y1[:px,py]  (loose region, sheet 1..15). Tight bounds are computed from pixels.
# The optional px,py is the sprite's pivot in sheet pixels - for character frames it is the ground
# contact point under the body, so a cycle can be drawn without the figure hopping between frames.
# ---------- Sheet1: miner frames ----------
m0:1:26,18,124,158
m1:1:124,18,220,158
m2:1:220,18,316,158
m3:1:316,18,410,158
m4:1:410,18,505,158
m5:1:505,18,600,158
m6:1:600,18,745,158
m7:1:745,18,845,158
m8:1:845,18,930,158
m9:1:930,18,1030,160
m10:1:1030,18,1128,160
m11:1:1128,18,1232,160
m12:1:1232,18,1344,160
# ---------- Sheet1: wood structures ----------
wood_post:1:40,170,85,332
wood_bench:1:95,170,258,292
wood_brace:1:258,170,340,252
wood_corner:1:340,170,410,248
wood_frame:1:408,170,492,332
wood_gate:1:505,170,672,332
timber_frame:1:505,170,672,332
wood_post2:1:692,170,732,332
ladder:1:768,170,828,332
ladder_diag:1:840,170,928,332
ladder_short:1:936,170,994,332
wood_post_s:1:100,272,140,332
wood_post_s2:1:212,272,252,332
wood_xbrace:1:255,250,340,332
wood_xframe:1:340,245,430,332
rail_corner:1:1002,172,1072,262
rails:1:1085,180,1245,234
rail_curve:1:1238,174,1324,322
# ---------- Sheet1: camp props ----------
cage:1:34,405,204,570
pulley_rope:1:220,345,312,540
pulley:1:326,345,445,572
bucket:1:452,432,512,520
ladder_tall:1:526,345,578,552
# ---------- Sheet1: terrain ----------
grass0:1:590,340,672,418
grass1:1:672,340,752,418
grass2:1:752,340,832,418
sand0:1:842,345,924,418
sand1:1:924,345,1004,418
stone0:1:1004,345,1084,418
stone1:1:1084,345,1164,418
stonehole0:1:1164,345,1244,418
stonehole1:1:1244,345,1324,418
dirt0:1:590,416,672,492
dirt1:1:672,416,752,492
dirt2:1:752,416,832,492
sand2:1:842,416,924,492
sand3:1:924,416,1004,492
stone2:1:1004,416,1084,492
stone3:1:1084,416,1164,492
stonedark0:1:1164,416,1244,492
stonedark1:1:1244,416,1324,492
clay0:1:590,490,672,572
clay1:1:672,490,752,572
clay2:1:752,490,832,572
sand4:1:842,490,924,572
sand5:1:924,490,1004,572
stone4:1:1004,490,1084,572
stone5:1:1084,490,1164,572
tilex0:1:1164,490,1244,572
tilex1:1:1244,490,1324,572
cave0:1:510,570,594,652
cave1:1:594,570,672,652
cave2:1:672,570,752,652
cave3:1:752,570,832,652
oregold0:1:842,570,924,652
oregold1:1:924,570,1004,652
oredark0:1:1004,570,1084,652
oredark1:1:1084,570,1164,652
cave4:1:1164,570,1244,652
cave5:1:1244,570,1324,652
wave0:1:20,660,98,736
wave1:1:98,660,178,736
wave2:1:178,660,258,736
wave3:1:258,660,340,736
wave4:1:340,660,420,736
wave5:1:420,660,500,736
deepwater0:1:512,652,592,736
deepwater1:1:592,652,672,736
deepwater2:1:672,652,752,736
deepwater3:1:752,652,832,736
deepwater4:1:832,652,912,736
waterfall:1:944,648,986,716
# the plain dark plate to the right of the waterfalls: backs every water tile so a pool reads as
# one sheet of water instead of a patchwork of wave and deep tiles
waterfill:1:1080,648,1172,744
# ---------- Sheet2: ore + gem tiles ----------
oretile0:2:20,20,100,100
oretile1:2:288,20,366,100
oretile2:2:554,20,632,100
oretile3:2:820,20,898,100
oretile4:2:1086,20,1164,100
chunk0_0:2:28,108,90,168
chunk0_1:2:108,108,170,168
chunk0_2:2:186,108,246,168
chunk1_0:2:296,110,356,166
chunk1_1:2:376,110,432,164
chunk1_2:2:455,108,512,164
chunk2_0:2:562,110,622,166
chunk2_1:2:642,110,698,164
chunk2_2:2:720,108,778,164
chunk3_0:2:830,110,884,164
chunk3_1:2:908,110,962,164
chunk3_2:2:986,108,1044,164
chunk4_0:2:1096,108,1150,152
chunk4_1:2:1170,108,1235,155
chunk4_2:2:1250,108,1310,155
gemtile0:2:20,190,100,270
gemtile1:2:288,190,366,270
gemtile2:2:554,190,632,270
gemtile3:2:820,190,898,270
gemtile4:2:1086,190,1164,270
gem0_0:2:30,278,88,336
gem0_1:2:112,280,166,336
gem0_2:2:186,274,248,336
gem1_0:2:300,278,354,336
gem1_1:2:380,280,432,336
gem1_2:2:452,274,516,336
gem2_0:2:564,278,620,336
gem2_1:2:644,280,698,336
gem2_2:2:718,274,782,336
gem3_0:2:830,278,888,336
gem3_1:2:910,280,964,336
gem3_2:2:984,274,1048,336
gem4_0:2:1094,278,1160,340
gem4_1:2:1172,280,1236,340
gem4_2:2:1250,274,1316,340
# ---------- Sheet2: explosives + props ----------
crate:2:28,364,120,460
dyn0:2:130,368,192,452
dyn1:2:192,365,262,452
dyn2:2:262,360,340,462
detonator0:2:344,372,416,462
detonator1:2:420,380,492,460
detonator2:2:496,382,588,462
spark:2:622,393,672,442
exp0:2:678,372,762,460
exp1:2:766,366,876,466
exp2:2:880,358,988,468
exp3:2:990,358,1098,466
smoke0:2:1050,370,1115,462
smoke1:2:1115,366,1215,462
smoke2:2:1240,368,1318,465
# ---------- Sheet2: terrain ----------
mud0:2:20,476,90,556
mud1:2:90,476,160,556
mud2:2:160,476,230,556
sandy0:2:238,476,308,556
sandy1:2:307,476,376,556
sandy2:2:376,476,446,556
red0:2:456,476,527,556
red1:2:526,476,596,556
red2:2:596,476,666,556
sandblock0:2:676,476,746,556
sandblock1:2:745,476,815,556
sandblock2:2:815,476,885,556
cracked0:2:893,476,963,556
cracked1:2:963,476,1033,556
cracked2:2:1033,476,1103,556
mossy0:2:1112,476,1182,556
mossy1:2:1182,476,1252,556
mossy2:2:1252,476,1322,556
# ---------- Sheet2: machinery ----------
bigmachine:2:30,596,426,738
pump0:2:490,640,590,736
pump1:2:698,640,806,736
pump2:2:796,646,876,736
pump3:2:894,636,1028,736
pump4:2:1140,640,1240,736
pump5:2:1234,664,1324,736
# ---------- Sheet3: UI ----------
heart_full:3:690,294,750,352
heart_half:3:754,294,814,352
heart_empty:3:820,294,878,352
heart_broken:3:884,294,944,352
heart_gold:3:948,294,1010,352
bar_health:3:30,276,324,370
bar_energy:3:30,393,324,486
slot:3:30,508,110,588
slot_hi:3:116,506,200,592
slot_row:3:235,510,460,588
slot_pick:3:496,510,574,588
slot_tnt:3:582,510,660,588
icon_coin:3:744,532,782,568
icon_ruby:3:784,532,824,568
icon_emerald:3:828,532,862,568
icon_coal:3:866,532,900,568
stopwatch:3:1232,264,1314,368
depthgauge:3:1048,388,1115,494
btn_start:3:692,620,788,662
btn_panel:3:50,633,226,710
banner_gameover:3:1040,687,1162,720
oil_full:3:768,383,828,497
oil_high:3:832,383,892,497
oil_low:3:895,383,955,497
oil_empty:3:957,383,1017,497
# ---------- Sheet4: rocks ----------
rocksand_big:4:22,28,166,172
rockgray_big:4:288,28,400,158
rockpale_big:4:552,26,696,172
rockmoss_big:4:818,25,962,172
rockvein_big:4:1086,28,1230,172
rocksand0:4:148,32,214,92
rockgray0:4:414,32,478,90
rockpale0:4:680,32,746,90
rockmoss0:4:948,32,1012,90
rockvein0:4:1216,32,1280,90
rocksand1:4:163,84,258,166
rockgray1:4:368,86,506,160
rockpale1:4:696,84,790,166
rockmoss1:4:964,82,1058,166
rockvein1:4:1230,86,1320,164
# ---------- Sheet4: platforms ----------
plat_plank:4:20,200,254,272
plat_bridge:4:274,200,516,276
plat_plank2:4:20,390,254,462
plat_walk:4:280,372,515,470
trestle:4:540,200,666,326
ramp:4:832,204,1064,332
beam:4:1090,200,1322,268
beam_truss:4:1088,278,1326,370
beam_span:4:1088,377,1326,470
# ---------- Sheet4: food / packs / lights ----------
bread0:4:24,514,110,592
bread1:4:118,516,204,590
bread2:4:212,516,294,586
bread3:4:298,514,390,594
bread4:4:398,510,484,596
pack0:4:525,510,612,601
pack1:4:621,504,715,604
pack2:4:723,497,814,606
pack3:4:821,490,924,608
light0:4:972,500,1030,602
light1:4:1056,490,1120,608
light2:4:1125,513,1204,600
light3:4:1238,504,1318,592
# ---------- Sheet4: tools ----------
pick0:4:22,625,134,734
pick1:4:138,625,250,736
pick2:4:257,625,368,736
pick3:4:369,621,488,740
tnt_stick:4:532,629,616,734
tnt_bundle:4:624,626,720,736
barrel:4:734,629,814,735
tnt_box:4:836,646,914,735
handpump:4:957,623,1040,716
pipepump:4:1089,623,1170,716
bigpump:4:1199,625,1322,736
# ---------- Sheet5: updated miner (idle 6, walk 8, jump 6, dig 6, climb 6) ----------
# The optional 5th field is the frame's pivot in sheet pixels: the ground contact point under
# the body. Every frame of a clip shares its clip's ground row, so the miner's feet stay put
# and only the pickaxe moves. Nudge the x where a wide swing pushes the sprite box sideways.
m5_idle0:5:320,18,404,130:362,127
m5_idle1:5:442,18,528,130:485,127
m5_idle2:5:567,18,638,130:603,127
m5_idle3:5:692,18,776,130:734,127
m5_idle4:5:815,18,899,130:857,127
m5_idle5:5:939,18,1023,130:981,127
m5_walk0:5:203,140,300,254:246,249
m5_walk1:5:336,140,417,254:365,249
m5_walk2:5:446,140,530,250:480,249
m5_walk3:5:554,140,670,256:602,249
m5_walk4:5:686,142,788,251:729,249
m5_walk5:5:813,140,902,256:854,249
m5_walk6:5:934,138,1022,250:975,249
m5_walk7:5:1059,140,1156,254:1102,249
m5_jump0:5:315,279,407,381:361,375
m5_jump1:5:433,257,533,379:483,375
m5_jump2:5:564,265,650,377:607,375
m5_jump3:5:682,273,776,379:719,375
m5_jump4:5:806,291,899,381:853,375
m5_jump5:5:939,278,1021,381:980,375
m5_dig0:5:303,395,393,499:348,495
m5_dig1:5:418,391,520,499:469,495
m5_dig2:5:558,402,666,500:612,495
m5_dig3:5:685,398,802,499:744,495
m5_dig4:5:818,397,916,500:867,495
m5_dig5:5:936,395,1021,499:979,495
m5_climb0:5:323,508,389,624:356,621
m5_climb1:5:449,508,514,624:482,621
m5_climb2:5:575,508,641,624:608,621
m5_climb3:5:702,508,767,624:735,621
m5_climb4:5:827,508,892,624:860,621
m5_climb5:5:951,507,1019,624:985,621
# ---------- Sheet6: crawl cycle (low profile, 8 frames) ----------
crawl0:6:26,328,167,444:97,440
crawl1:6:182,331,331,443:257,440
crawl2:6:334,347,509,442:402,440
crawl3:6:523,318,673,440:578,440
crawl4:6:682,329,825,444:754,440
crawl5:6:836,316,991,442:914,440
crawl6:6:996,349,1164,442:1055,440
crawl7:6:1177,327,1319,443:1248,440
# ---------- Sheet8: shelter levels 1..9 (small -> large) ----------
shelter0:8:34,93,338,195
shelter1:8:351,40,636,195
shelter2:8:655,49,955,195
shelter3:8:969,29,1311,196
shelter4:8:497,241,850,450
shelter5:8:884,213,1288,450
shelter6:8:53,250,462,450
shelter7:8:115,458,620,746
shelter8:8:659,445,1228,745
# ---------- Sheet9: ladder climb cycle (back view, 6 frames) ----------
m9_climb0:9:150,116,286,357:218,346
m9_climb1:9:333,115,467,357:400,346
m9_climb2:9:514,115,649,357:582,346
m9_climb3:9:695,114,830,357:763,346
m9_climb4:9:877,114,1012,356:945,346
m9_climb5:9:1057,112,1195,358:1126,346
# ---------- Sheet10: epic treasures ----------
epic_bars_gold:10:345,229,528,362
epic_bars_silver:10:699,242,861,355
epic_coins:10:1184,237,1319,353
epic_goldsack:10:858,60,1080,218
epic_chest:10:30,42,224,208
epic_map:10:568,387,750,548
epic_compass:10:28,373,196,551
epic_watch:10:215,379,381,544
epic_goblet:10:1208,384,1313,547
epic_necklace:10:763,378,976,555
epic_crown:10:214,567,398,732
epic_chest_gems:10:478,20,702,218
# ---------- Sheet11: overhead mining while standing (7 frames) ----------
m11_dig0:11:44,315,197,516:121,510
m11_dig1:11:211,305,392,515:302,510
m11_dig2:11:402,298,571,516:487,510
m11_dig3:11:614,258,762,516:688,510
m11_dig4:11:787,220,944,518:866,510
m11_dig5:11:975,247,1121,519:1048,510
m11_dig6:11:1152,317,1308,516:1230,510
# ---------- Sheet12: overhead mining while crawling (7 frames) ----------
m12_dig0:12:22,330,184,455:103,449
m12_dig1:12:212,318,365,451:274,449
m12_dig2:12:388,304,546,451:452,449
m12_dig3:12:576,292,753,451:655,449
m12_dig4:12:771,277,958,456:865,449
m12_dig5:12:969,300,1149,455:1044,449
m12_dig6:12:1161,329,1324,455:1243,449
# ---------- Sheet13: mining the floor ahead while crawling (7 frames) ----------
m13_dig0:13:22,330,185,455:104,449
m13_dig1:13:212,318,365,451:289,449
m13_dig2:13:390,295,549,451:455,449
m13_dig3:13:565,321,763,451:654,449
m13_dig4:13:766,323,969,459:853,449
m13_dig5:13:970,328,1155,456:1053,449
m13_dig6:13:1161,328,1324,455:1243,449
# ---------- Sheet14: camp set-pieces (22) ----------
# the clutter of a working claim: boxes, barrels, a fire, tool racks and a hoist, drawn on the
# surface where the scattered boulders used to stand
set_crate:14:60,50,200,190
set_crates2:14:245,35,420,190
set_crates_big:14:480,25,690,200
set_barrel:14:755,55,855,180
set_barrel_side:14:915,60,1050,185
set_barrels:14:1115,50,1280,185
set_wheelbarrow:14:45,220,255,370
set_lantern_post:14:330,200,465,375
set_lantern:14:525,235,625,365
set_campfire:14:695,230,870,375
set_bucket:14:950,240,1040,360
set_cookpot:14:1120,200,1280,375
set_logpile:14:65,395,250,518
set_woodpile:14:315,395,505,520
set_toolrack:14:580,380,765,528
set_hitching:14:840,405,1025,520
set_workbench:14:1095,390,1280,528
set_winch:14:55,528,325,735
set_hoist:14:395,545,550,735
set_spool:14:625,595,810,735
set_ladder:14:885,560,980,735
set_rails:14:1045,575,1285,720
# ---------- Sheet15: buildings (two homesteads + the trading post) ----------
bld_shed:15:15,262,450,532
bld_cabin:15:450,232,898,530
bld_store:15:898,238,1330,532
# ---------- Sheets 16 + 17: the loose decoration pictures ----------
# Two single-picture sheets stand beside the strips: sheet 16 is Horses.jpeg (the pair hitched to
# their rail) and sheet 17 is Wagon.jpeg (the covered wagon). One loose region per sheet covers the
# whole picture; like the buildings of sheets 8 and 15 they key tight (see SpriteAtlas.KeysTight),
# because both drawings are outlined in near-black and a plain key would eat the legs off the horses
# and the spokes out of the wagon's wheels.
deco_horses:16:300,160,1050,645
deco_wagon:17:270,130,1160,650
""";
}

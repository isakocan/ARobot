"""Kurgu planı. sahne: ([(klip, klipteki başlangıç, süre[, (yakınlaşma, x, y)])], {cümle: sahnedeki başlangıç anı})"""
SAHNELER = {
 'oda': ([('kesif', 0., 8.4)], dict(oda1=.6, oda2=4.4)),
 'baslik': ([('foto', 1.9, 3.6)], {}),
 'is': ([('gel', .3, 9.)], dict(is1=.7, is2=5.8)),
 'robot': ([('kesif', 1.2, 12.2)], dict(robot1=.5, robot2=7.3)),
 'kule': ([('kule', .2, 9.)], dict(kule1=.7)),
 'kanit': ([('kanit', 1.6, 6.2), ('kanit', 12.2, 7.6, (1.85, .495, .5))], dict(kanit1=.6, kanit2=7.4, kanit3=10.6)),
 'kovala': ([('kovala', 1.4, 9.6), ('kovala', 15.4, 10.8)], dict(kovala1=.7, kovala2=6.2, kovala3=17.2)),
 'foto': ([('foto', 2.6, 8.4)], dict(foto1=.6, foto2=3.6)),
 'teshis': ([('teshis', .5, 7.)], dict(teshis1=.6)),
 'portal': ([('portal', .2, 7.)], dict(portal1=.4)),
 'kacti': ([('kacti', 3., 13.2)], dict(kacti1=.6, kacti2=3.9, kacti3=7.9)),
 'yakala': ([('yakala', 9.6, 9.2), ('yakala', 21.6, 2.9)], dict(yakala1=.3, yakala2=5.)),
 'kapanis': ([('yakala', 3., 9.6)], dict(kapanis1=.6)),
}
SES_KAT = dict(baslik=.6, robot=.5)      # oyunun sesi bu sahnelerde daha kısık

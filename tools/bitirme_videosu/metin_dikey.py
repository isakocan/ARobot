"""Dikey (reels) videonun İngilizce anlatımı: robot önde, konuşur gibi, sahne başına bir iki tam cümle. Her parça: (ad, sahne, metin, sesten önce boşluk sn). '|' altyazıyı böler."""
SES, HIZ = 'af_heart', .96
METIN = [
    ('r_acilis1', 'acilis', 'This is a real robot,| driving through| a real hallway.', .5),
    ('r_acilis2', 'acilis', 'And when we start the game,| that hallway| turns into a racetrack.', .5),
    ('r_robot1', 'robot', 'Let\'s start with the robot.| It has four wheels,| each with its own motor,| and a 360-degree camera on top.', .5),
    ('r_robot2', 'robot', 'An Arduino controls the motors,| and a small Jetson computer| sends the live video| to our app over Wi-Fi.', .5),
    ('r_kamera', 'kamera', 'The camera has two wide lenses,| so a single picture shows| everything around the robot.', .4),
    ('r_surus1', 'surus', 'In the game,| the robot becomes your car.| When you steer,| the app tells the wheels| how fast to turn.', .4),
    ('r_teker1', 'teker', 'If both sides| turn at the same speed,| the robot goes straight.', .15),
    ('r_teker2', 'teker', 'If one side is faster,| it turns.', .5),
    ('r_teker3', 'teker', 'And if the connection is lost,| it stops by itself.', .6),
    ('d_isaret', 'isaret', 'To keep track of the robot,| we placed a few printed markers| around the room.| When its camera sees one,| the app works out| where the robot is.', .4),
    ('r_odo', 'odo', 'It also watches the floor| slide past under the robot,| so it knows the position| at every moment.', .4),
    ('d_derin1', 'derin', 'Then a neural network| looks at the same picture| and estimates how far away| everything is.', .4),
    ('d_derin2', 'derin', 'That\'s how the app| finds the open floor,| and draws the track on it.', .45),
    ('d_yaris1', 'yaris', 'After that, you just race.| The track, the coins and the boosts| all stay in place| on the real floor.', 1.1),
    ('d_yaris2', 'yaris', 'And since the camera sees| in every direction,| you can look around| while you drive.', .9),
    ('d_kapanis', 'kapanis', 'So with one camera| and a few printed markers,| an ordinary room| becomes a place to play.', .5),
]

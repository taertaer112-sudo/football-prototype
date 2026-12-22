# Calibration results

Each file: seed,home_goals,away_goals,shots,passes,completed,tackles,fouls,cards,interceptions,possession,pass_lost,pass_out,shot_buckets,goals

- phase2-df2fe84-40m.csv - accepted state (goals 2.70, shots 22.8, passes 814, accuracy 80.2%)
- branch-cover-40m.csv - cover defender (goals 3.20, shots 21.7, passes 776, accuracy 80.3%)
- branch-perfect-prediction-rejected-40m.csv - rejected: pass_out collapsed to 0.1, accuracy 88% is an artifact

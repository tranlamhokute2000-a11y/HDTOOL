; DWG thu 2 (don vi MET, INSUNITS 6) cho Dung Luoi Truc Tu CAD - cac kieu ve con lai:
; truc kieu Revit chi ve 2 dau, bubble polyline bulge / hinh vuong / 2 cung ARC, net truc ho khong cham bubble,
; bubble gap khuc, dau mat cat (nhieu), truc cong + truc huong tam, ten truc chi la chu, xref duong dan tuong doi.
(setvar "FILEDIA" 0) (setvar "CMDDIA" 0) (setvar "OSMODE" 0) (setvar "INSUNITS" 6)
(command "_.ERASE" (ssget "X") "")
(defun mkl (lay p1 p2) (entmake (list '(0 . "LINE") (cons 8 lay) (cons 10 p1) (cons 11 p2))))
(defun mkc (lay c r) (entmake (list '(0 . "CIRCLE") (cons 8 lay) (cons 10 c) (cons 40 r))))
(defun mka (lay c r a0 a1) (entmake (list '(0 . "ARC") (cons 8 lay) (cons 10 c) (cons 40 r) (cons 50 a0) (cons 51 a1))))
(defun mkt (lay c h s) (entmake (list '(0 . "TEXT") (cons 8 lay) (cons 10 c) (cons 11 c) (cons 40 h) (cons 1 s) '(72 . 4) '(73 . 0))))
(defun pt (x y) (list (float x) (float y) 0.0))
(defun polar2 (c a r) (pt (+ (car c) (* r (cos a))) (+ (cadr c) (* r (sin a)))))
(defun bub (c s) (mkc "G-IDEN" c 0.4) (mkt "G-IDEN" c 0.35 s))
; bubble polyline 2 dinh bulge 1
(defun bubpl (c s) (entmake (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") '(8 . "G-IDEN") '(100 . "AcDbPolyline") '(90 . 2) '(70 . 1)
  (cons 10 (list (- (car c) 0.4) (cadr c))) '(42 . 1.0) (cons 10 (list (+ (car c) 0.4) (cadr c))) '(42 . 1.0))) (mkt "G-IDEN" c 0.35 s))
; bubble hinh vuong canh 0.8
(defun bubsq (c s / x y) (setq x (car c) y (cadr c))
  (entmake (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") '(8 . "G-IDEN") '(100 . "AcDbPolyline") '(90 . 4) '(70 . 1)
    (list 10 (- x 0.4) (- y 0.4)) (list 10 (+ x 0.4) (- y 0.4)) (list 10 (+ x 0.4) (+ y 0.4)) (list 10 (- x 0.4) (+ y 0.4)))) (mkt "G-IDEN" c 0.35 s))
; bubble 2 cung ARC
(defun bubarc (c s) (mka "G-IDEN" c 0.4 0.0 pi) (mka "G-IDEN" c 0.4 pi (* 2 pi)) (mkt "G-IDEN" c 0.35 s))
; ---- Mat bang 1: truc doc kieu Revit (chi ve 2 dau), truc ngang 4 kieu bubble ----
(foreach v (quote ((0 "1") (6 "2") (12 "3") (18 "4")))
  (mkl "G-AXIS" (pt (car v) -3) (pt (car v) -1.5)) (bub (pt (car v) -3.4) (cadr v))
  (mkl "G-AXIS" (pt (car v) 19.5) (pt (car v) 21)) (if (/= (cadr v) "4") (bub (pt (car v) 21.4) (cadr v)))) ; truc 4: dau tren khong bubble
(mkl "G-AXIS" (pt -3 0) (pt 21 0)) (bubpl (pt -3.4 0) "A") (bubpl (pt 21.4 0) "A")
(mkl "G-AXIS" (pt -3 6) (pt 21 6)) (bubsq (pt -3.4 6) "B") (bubsq (pt 21.4 6) "B")
(mkl "G-AXIS" (pt -2.7 12) (pt 20.7 12)) (bubarc (pt -3.4 12) "C") (bubarc (pt 21.4 12) "C")
(mkl "G-AXIS" (pt -3 18) (pt 21 18)) (bub (pt -3.4 18) "D")
(mkl "G-AXIS" (pt 21 18) (pt 21.6 18.8)) (mkl "G-AXIS" (pt 21.6 18.8) (pt 22.6 18.8)) (bub (pt 23.0 18.8) "D")
; dau mat cat: vong tron 2 chu + net cat xuyen qua -> khong phai truc
(mkl "A-SECT" (pt 3 -6) (pt 15 -6)) (mkc "A-SECT" (pt 9 -6) 0.6) (mkt "A-SECT" (pt 9 -5.75) 0.3 "1") (mkt "A-SECT" (pt 9 -6.25) 0.25 "A-301")
; tuong + cot (nhieu)
(mkl "A-WALL" (pt -0.2 -0.2) (pt 18.2 -0.2)) (mkl "A-WALL" (pt 18.2 -0.2) (pt 18.2 18.2))
(foreach x '(0 6 12 18) (foreach y '(0 6 12 18) (mkc "S-COLS" (pt x y) 0.25)))
; ---- Mat bang 2: truc cong (tam 60,-10; R 10 16 22) + 5 truc huong tam ----
(setq cc (pt 60 -10) a0 (/ (* 20 pi) 180) a1 (/ (* 160 pi) 180))
(foreach v '((10 "A") (16 "B") (22 "C"))
  (mka "G-AXIS" cc (car v) a0 a1)
  (bub (polar2 (polar2 cc a1 (car v)) (+ a1 (/ pi 2)) 0.4) (cadr v))
  (bub (polar2 (polar2 cc a0 (car v)) (- a0 (/ pi 2)) 0.4) (cadr v)))
(foreach v '((30 "1") (60 "2") (90 "3") (120 "4") (150 "5"))
  (setq a (/ (* (car v) pi) 180))
  (mkl "G-AXIS" (polar2 cc a 8) (polar2 cc a 24)) (bub (polar2 cc a 24.4) (cadr v)))
; ---- Mat bang 3: ten truc chi la chu o dau net (khong vong tron) ----
(foreach v '((100 "X1") (106 "X2") (112 "X3")) (mkl "G-AXIS" (pt (car v) 0) (pt (car v) 15)) (mkt "G-IDEN" (pt (car v) 15.6) 0.35 (cadr v)))
(foreach v '((3 "Y1") (10 "Y2")) (mkl "G-AXIS" (pt 97 (car v)) (pt 115 (car v))) (mkt "G-IDEN" (pt 115.7 (car v)) 0.35 (cadr v)))
; ---- Bay: o chu nhat ghi dien tich "5M2" o dau net dai (khong phai truc) ----
(defun boxt (c s / x y) (setq x (car c) y (cadr c))
  (entmake (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") '(8 . "A-AREA") '(100 . "AcDbPolyline") '(90 . 4) '(70 . 1)
    (cons 10 (list (- x 0.6) (- y 0.3))) (cons 10 (list (+ x 0.6) (- y 0.3))) (cons 10 (list (+ x 0.6) (+ y 0.3))) (cons 10 (list (- x 0.6) (+ y 0.3)))))
  (mkt "A-AREA" c 0.35 s))
(foreach x '(130 134 138) (mkl "A-HIDDEN" (pt x 0) (pt x 20)) (boxt (pt x 20.3) "5M2") (boxt (pt x -0.3) "5M2"))
(mkl "A-HIDDEN" (pt 128 10) (pt 140 10)) (boxt (pt 140.6 10) "5M2")
; ---- Xref duong dan tuong doi ----
(setvar "REFPATHTYPE" 1)
(command "_.-XREF" "_A" "__XREF__" (pt 0 -60) 1 1 0)
(command "_.SAVEAS" "2018" "__OUT__")
(princ)

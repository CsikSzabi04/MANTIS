package main

import (
	"database/sql"
	"fmt"
	"net/http"
	"os/exec"
	"strconv"
)

var db *sql.DB

func search(w http.ResponseWriter, r *http.Request) {
	name := r.URL.Query().Get("name")
	rows, _ := db.Query("SELECT * FROM users WHERE name = '" + name + "'") // RES: sql.injection
	defer rows.Close()
	rows2, _ := db.Query("SELECT * FROM users WHERE name = $1", name)
	defer rows2.Close()
	q := fmt.Sprintf("SELECT * FROM users WHERE name = '%s'", name)
	db.Exec(q) // RES: sql.injection
	fmt.Fprintf(w, "<h1>%s</h1>", name) // RES: inj.xss
}

func byID(w http.ResponseWriter, r *http.Request) {
	id, err := strconv.Atoi(r.URL.Query().Get("id"))
	if err != nil {
		return
	}
	db.Query("SELECT * FROM users WHERE id = " + strconv.Itoa(id))
}

func ping(w http.ResponseWriter, r *http.Request) {
	host := r.FormValue("host")
	out, _ := exec.Command("sh", "-c", "ping -c 1 "+host).Output() // RES: inj.command
	exec.Command("ping", "-c", "1", host).Run()
	w.Write(out)
}

func fetch(w http.ResponseWriter, r *http.Request) {
	u := r.FormValue("url")
	resp, _ := http.Get(u) // RES: inj.ssrf
	defer resp.Body.Close()
	next := r.FormValue("next")
	http.Redirect(w, r, next, http.StatusFound) // RES: inj.redirect
}

func runQuery(s string) {
	db.Exec("DELETE FROM logs WHERE tag = '" + s + "'") // RES: sql.injection
}

func cleanup(w http.ResponseWriter, r *http.Request) {
	runQuery(r.FormValue("tag"))
}

func main() {
	http.HandleFunc("/search", search)
	http.HandleFunc("/id", byID)
	http.HandleFunc("/ping", ping)
	http.HandleFunc("/fetch", fetch)
	http.HandleFunc("/cleanup", cleanup)
	http.ListenAndServe(":8080", nil)
}

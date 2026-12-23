<?php
class Post extends Model { protected $guarded = []; } // RES: logic.mass-assign
class PostController extends Controller {
    public function store(Request $request) {
        Post::create($request->all()); // RES: logic.mass-assign
        Post::create($request->only(['title']));
    }
}
